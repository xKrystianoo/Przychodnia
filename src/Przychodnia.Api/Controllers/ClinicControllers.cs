using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Przychodnia.Application;

namespace Przychodnia.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IUserDirectory _users;
    private readonly IPasswordHasher _passwords;
    private readonly IConfiguration _configuration;

    public AuthController(IUserDirectory users, IPasswordHasher passwords, IConfiguration configuration)
    {
        _users = users;
        _passwords = passwords;
        _configuration = configuration;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByEmailAsync(request.Email, cancellationToken);
        if (user is null || !_passwords.Verify(user.PasswordHash, request.Password))
        {
            return Unauthorized(new { error = "Nieprawidłowy e-mail albo hasło." });
        }

        var patientId = await _users.PatientIdForUserAsync(user.Id, cancellationToken);
        var doctorId = await _users.DoctorIdForUserAsync(user.Id, cancellationToken);
        return Ok(new
        {
            token = IssueToken(user, patientId, doctorId),
            fullName = user.FullName,
            role = user.Role.ToString(),
            patientId,
            doctorId,
            avatarData = user.AvatarData
        });
    }

    private string IssueToken(LoginUser user, Guid? patientId, Guid? doctorId)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new("name", user.FullName),
            new("role", user.Role.ToString())
        };
        if (patientId is Guid patient)
        {
            claims.Add(new Claim("patient_id", patient.ToString()));
        }

        if (doctorId is Guid doctor)
        {
            claims.Add(new Claim("doctor_id", doctor.ToString()));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
        var issuer = _configuration["Jwt:Issuer"] ?? "przychodnia";
        var token = new JwtSecurityToken(
            issuer,
            issuer,
            claims,
            expires: DateTime.UtcNow.AddHours(12),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

[ApiController]
[Authorize]
[Route("api/doctors")]
public sealed class DoctorsController : ControllerBase
{
    private readonly IClinicQuery _query;
    private readonly ISlotEditor _slots;
    private readonly IDoctorFeedback _feedback;

    public DoctorsController(IClinicQuery query, ISlotEditor slots, IDoctorFeedback feedback)
    {
        _query = query;
        _slots = slots;
        _feedback = feedback;
    }

    [HttpGet]
    public async Task<IReadOnlyList<DoctorListItem>> List(
        [FromQuery] string? q,
        [FromQuery] string? specialization,
        [FromQuery] string? city,
        CancellationToken cancellationToken)
    {
        return await _query.DoctorsAsync(q, specialization, city, ViewerPatient(), cancellationToken);
    }

    [HttpGet("saved")]
    [Authorize(Roles = "Patient")]
    public async Task<IReadOnlyList<DoctorListItem>> Saved(CancellationToken cancellationToken)
    {
        var patientId = Guid.Parse(User.FindFirst("patient_id")!.Value);
        var doctors = await _query.DoctorsAsync(null, null, null, patientId, cancellationToken);
        return doctors.Where(doctor => doctor.Saved).ToList();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DoctorListItem>> Get(Guid id, CancellationToken cancellationToken)
    {
        var doctor = (await _query.DoctorsAsync(null, null, null, ViewerPatient(), cancellationToken))
            .FirstOrDefault(item => item.Id == id);
        return doctor is null ? NotFound(new { error = "Nie ma takiego lekarza." }) : doctor;
    }

    [HttpGet("{id:guid}/slots")]
    public async Task<IReadOnlyList<CalendarEntry>> Slots(Guid id, CancellationToken cancellationToken)
    {
        var from = DateTime.UtcNow;
        Guid? viewer = Guid.TryParse(User.FindFirst("patient_id")?.Value, out var patientId) ? patientId : null;
        var entries = await _query.CalendarAsync(id, from, from.AddDays(370), viewer, cancellationToken);
        if (User.FindFirst("role")?.Value != "Patient")
        {
            return entries;
        }

        return entries.Select(entry => entry with { PatientName = null }).ToList();
    }

    [HttpPut("{id:guid}/slots/{slotId:guid}")]
    [Authorize(Roles = "Doctor")]
    public async Task<IActionResult> EditSlot(Guid id, Guid slotId, [FromBody] SlotEdit request, CancellationToken cancellationToken)
    {
        var doctorId = User.FindFirst("doctor_id")?.Value;
        if (!Guid.TryParse(doctorId, out var ownId) || ownId != id)
        {
            throw new ForbiddenException("Możesz zmieniać tylko własny grafik.");
        }

        await _slots.EditAsync(id, slotId, request.Closed, request.Note, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/reviews")]
    public async Task<IReadOnlyList<ReviewItem>> Reviews(Guid id, CancellationToken cancellationToken)
    {
        return await _feedback.ReviewsAsync(id, ViewerPatient(), cancellationToken);
    }

    [HttpPost("{id:guid}/reviews")]
    [Authorize(Roles = "Patient")]
    public async Task<IActionResult> Review(Guid id, [FromBody] ReviewRequest request, CancellationToken cancellationToken)
    {
        await _feedback.WriteReviewAsync(RequiredPatient(), id, request.Stars, request.Text, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/save")]
    [Authorize(Roles = "Patient")]
    public async Task<IActionResult> Save(Guid id, CancellationToken cancellationToken)
    {
        var saved = await _feedback.ToggleSavedAsync(RequiredPatient(), id, cancellationToken);
        return Ok(new { saved });
    }

    private Guid? ViewerPatient()
    {
        return Guid.TryParse(User.FindFirst("patient_id")?.Value, out var patientId) ? patientId : null;
    }

    private Guid RequiredPatient()
    {
        if (ViewerPatient() is not Guid patientId)
        {
            throw new ForbiddenException("Brak profilu wymaganego dla tej operacji.");
        }

        return patientId;
    }
}

[ApiController]
[Authorize]
[Route("api/appointments")]
public sealed class AppointmentsController : ControllerBase
{
    private readonly IClinicQuery _query;
    private readonly BookAppointmentHandler _book;
    private readonly HoldSlotHandler _hold;
    private readonly ReleaseHoldHandler _release;
    private readonly CancelAppointmentHandler _cancel;
    private readonly CompleteAppointmentHandler _complete;
    private readonly NoShowAppointmentHandler _noShow;

    public AppointmentsController(
        IClinicQuery query,
        BookAppointmentHandler book,
        HoldSlotHandler hold,
        ReleaseHoldHandler release,
        CancelAppointmentHandler cancel,
        CompleteAppointmentHandler complete,
        NoShowAppointmentHandler noShow)
    {
        _query = query;
        _book = book;
        _hold = hold;
        _release = release;
        _cancel = cancel;
        _complete = complete;
        _noShow = noShow;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var role = User.FindFirst("role")?.Value;
        IReadOnlyList<AppointmentDetails> items = role switch
        {
            "Patient" => await _query.ForPatientAsync(RequiredGuid("patient_id"), cancellationToken),
            "Doctor" => await _query.ForDoctorAsync(RequiredGuid("doctor_id"), cancellationToken),
            "Reception" => await _query.AllAsync(cancellationToken),
            _ => Array.Empty<AppointmentDetails>()
        };
        return Ok(items);
    }

    [HttpPost]
    [Authorize(Roles = "Patient")]
    public async Task<IActionResult> Book([FromBody] BookSlotRequest request, CancellationToken cancellationToken)
    {
        var id = await _book.Handle(RequiredGuid("patient_id"), request.SlotId, cancellationToken);
        return Created($"/api/appointments/{id}", new { id });
    }

    [HttpPost("hold")]
    [Authorize(Roles = "Patient")]
    public async Task<IActionResult> Hold([FromBody] BookSlotRequest request, CancellationToken cancellationToken)
    {
        var hold = await _hold.Handle(RequiredGuid("patient_id"), request.SlotId, cancellationToken);
        return Ok(new { heldUntil = hold.HeldUntil, startsAt = hold.StartsAt, endsAt = hold.EndsAt, visitPrice = hold.VisitPrice });
    }

    [HttpPost("release")]
    [Authorize(Roles = "Patient")]
    public async Task<IActionResult> Release([FromBody] BookSlotRequest request, CancellationToken cancellationToken)
    {
        await _release.Handle(RequiredGuid("patient_id"), request.SlotId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = "Patient,Doctor,Reception")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var role = User.FindFirst("role")?.Value;
        await _cancel.Handle(
            id,
            role == "Patient" ? RequiredGuid("patient_id") : null,
            role == "Doctor" ? RequiredGuid("doctor_id") : null,
            cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/complete")]
    [Authorize(Roles = "Doctor")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteVisitRequest request, CancellationToken cancellationToken)
    {
        await _complete.Handle(id, RequiredGuid("doctor_id"), request.Diagnosis, request.Recommendations, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/no-show")]
    [Authorize(Roles = "Doctor,Reception")]
    public async Task<IActionResult> NoShow(Guid id, CancellationToken cancellationToken)
    {
        var role = User.FindFirst("role")?.Value;
        await _noShow.Handle(id, role == "Doctor" ? RequiredGuid("doctor_id") : null, cancellationToken);
        return NoContent();
    }

    private Guid RequiredGuid(string claim)
    {
        var value = User.FindFirst(claim)?.Value;
        if (!Guid.TryParse(value, out var id))
        {
            throw new ForbiddenException("Brak profilu wymaganego dla tej operacji.");
        }

        return id;
    }
}

[ApiController]
[Authorize]
[Route("api/records")]
public sealed class RecordsController : ControllerBase
{
    private readonly IClinicQuery _query;

    public RecordsController(IClinicQuery query)
    {
        _query = query;
    }

    [HttpGet("mine")]
    [Authorize(Roles = "Patient")]
    public async Task<IReadOnlyList<RecordItem>> Mine(CancellationToken cancellationToken)
    {
        var patientId = Guid.Parse(User.FindFirst("patient_id")!.Value);
        return await _query.HistoryAsync(patientId, cancellationToken);
    }

    [HttpGet]
    [Authorize(Roles = "Doctor,Reception")]
    public async Task<IReadOnlyList<RecordItem>> ForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        return await _query.HistoryAsync(patientId, cancellationToken);
    }
}

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationLog _log;

    public NotificationsController(INotificationLog log)
    {
        _log = log;
    }

    [HttpGet]
    public async Task<IReadOnlyList<StoredNotice>> Latest(CancellationToken cancellationToken)
    {
        return await _log.LatestAsync(20, cancellationToken);
    }
}

[ApiController]
[Authorize]
[Route("api/me")]
public sealed class ProfileController : ControllerBase
{
    private readonly IProfileStore _profiles;

    public ProfileController(IProfileStore profiles)
    {
        _profiles = profiles;
    }

    [HttpGet]
    public async Task<ActionResult<OwnProfile>> Get(CancellationToken cancellationToken)
    {
        var profile = await _profiles.GetAsync(RequiredUserId(), cancellationToken);
        return profile is null ? NotFound(new { error = "Nie ma takiego konta." }) : profile;
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] ProfileUpdate request, CancellationToken cancellationToken)
    {
        await _profiles.UpdateAsync(RequiredUserId(), request, cancellationToken);
        return NoContent();
    }

    [HttpPut("hours")]
    [Authorize(Roles = "Doctor")]
    public async Task<IActionResult> Hours([FromBody] List<HoursEdit> hours, CancellationToken cancellationToken)
    {
        await _profiles.UpdateHoursAsync(RequiredUserId(), hours, cancellationToken);
        return NoContent();
    }

    private Guid RequiredUserId()
    {
        var value = User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(value, out var id))
        {
            throw new ForbiddenException("Brak profilu wymaganego dla tej operacji.");
        }

        return id;
    }
}

public sealed record LoginRequest(string Email, string Password);
public sealed record BookSlotRequest(Guid SlotId);
public sealed record ReviewRequest(int Stars, string Text);
public sealed record CompleteVisitRequest(string Diagnosis, string Recommendations);
