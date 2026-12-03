import { useEffect, useMemo, useState } from "react";
import { api } from "./api";

const STATUS = {
  Scheduled: "Zaplanowana",
  Completed: "Zakończona",
  Cancelled: "Anulowana",
  NoShow: "Nieobecność"
};

const ACCOUNTS = [
  ["jan@demo.pl", "Pacjent"],
  ["ewa@demo.pl", "Pacjentka z wizytą"],
  ["anna@demo.pl", "Lekarz, kardiologia"],
  ["piotr@demo.pl", "Lekarz, medycyna rodzinna"],
  ["recepcja@demo.pl", "Recepcja"]
];

const ROLE = { Patient: "Pacjent", Doctor: "Lekarz", Reception: "Recepcja" };

function when(iso) {
  return new Date(iso).toLocaleString("pl-PL", {
    timeZone: "Europe/Warsaw",
    weekday: "short",
    day: "2-digit",
    month: "short",
    hour: "2-digit",
    minute: "2-digit"
  });
}

function timeOnly(iso) {
  return new Date(iso).toLocaleTimeString("pl-PL", {
    timeZone: "Europe/Warsaw",
    hour: "2-digit",
    minute: "2-digit"
  });
}

function dayLabel(iso) {
  return new Date(iso).toLocaleDateString("pl-PL", {
    timeZone: "Europe/Warsaw",
    weekday: "long",
    day: "numeric",
    month: "long"
  });
}

function fold(value) {
  return (value || "")
    .toLocaleLowerCase("pl")
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .replaceAll("ł", "l");
}

function initials(name) {
  return name.split(" ").filter(Boolean).slice(0, 2).map((part) => part[0]).join("").toUpperCase();
}

function avatarColor(name) {
  const colors = ["#0f6b64", "#8d4e16", "#1d4e89", "#6b3f69", "#3f6b4a", "#8a3d3d"];
  const index = [...name].reduce((sum, char) => sum + char.charCodeAt(0), 0) % colors.length;
  return colors[index];
}

function groupByDay(items, getIso) {
  const groups = new Map();
  for (const item of items) {
    const label = dayLabel(getIso(item));
    if (!groups.has(label)) groups.set(label, []);
    groups.get(label).push(item);
  }
  return [...groups.entries()];
}

function doctorsLabel(count) {
  const mod10 = count % 10;
  const mod100 = count % 100;
  if (count === 1) return "1 lekarz";
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return `${count} lekarze`;
  return `${count} lekarzy`;
}

function rankDoctor(name) {
  if (name.includes("Lewandowska")) return 0;
  if (name.includes("Mazur")) return 1;
  return 2;
}

export default function App() {
  const [session, setSession] = useState(() => {
    const raw = sessionStorage.getItem("przychodnia");
    return raw ? JSON.parse(raw) : null;
  });

  function login(next) {
    sessionStorage.setItem("przychodnia", JSON.stringify(next));
    setSession(next);
  }

  function logout() {
    sessionStorage.removeItem("przychodnia");
    setSession(null);
  }

  if (!session) return <Login onSuccess={login} />;

  return (
    <>
      <header className="topbar">
        <div className="brand">
          <span className="mark" aria-hidden="true">+</span>
          <div>
            <strong>Przychodnia</strong>
            <p>{ROLE[session.role] || session.role}</p>
          </div>
        </div>
        <div className="who">
          <span>{session.fullName}</span>
          <button className="secondary" onClick={logout}>Wyloguj</button>
        </div>
      </header>
      {session.role === "Patient" && (
        <nav className="subnav">
          <a href="#umow">Umów wizytę</a>
          <a href="#moje-wizyty">Moje wizyty</a>
          <a href="#kartoteka">Kartoteka</a>
        </nav>
      )}
      <main className="layout">
        <section className="stack">
          {session.role === "Patient" && <PatientDesk session={session} />}
          {session.role === "Doctor" && <DoctorDesk session={session} />}
          {session.role === "Reception" && <ReceptionDesk session={session} />}
        </section>
        <Notifications token={session.token} />
      </main>
    </>
  );
}

function Login({ onSuccess }) {
  const [email, setEmail] = useState("jan@demo.pl");
  const [password, setPassword] = useState("demo123");
  const [error, setError] = useState("");

  async function submit(event) {
    event.preventDefault();
    setError("");
    try {
      onSuccess(await api("/api/auth/login", { method: "POST", body: { email, password } }));
    } catch (reason) {
      setError(reason.message);
    }
  }

  return (
    <div className="login-screen">
      <section className="login-brand">
        <span className="mark" aria-hidden="true">+</span>
        <h1>Przychodnia</h1>
        <p className="lead">Umów wizytę, zobacz wolne terminy lekarza i prowadź kartotekę po wizycie.</p>
        <ul>
          <li>Specjalizacje, profil lekarza i godziny przyjęć</li>
          <li>Pacjent rezerwuje, lekarz prowadzi kalendarz, recepcja ogarnia całą przychodnię</li>
          <li>Powiadomienie dochodzi z kolejki i nie zatrzymuje ekranu</li>
        </ul>
      </section>
      <form className="login-card" onSubmit={submit}>
        <h2>Zaloguj się</h2>
        <p className="hint">Hasło każdego konta demo: <code>demo123</code></p>
        <label>
          E-mail
          <input value={email} autoComplete="username" onChange={(event) => setEmail(event.target.value)} />
        </label>
        <label>
          Hasło
          <input type="password" autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} />
        </label>
        {error && <p className="error">{error}</p>}
        <button className="primary" type="submit">Zaloguj</button>
        <div className="accounts">
          {ACCOUNTS.map(([account, role]) => (
            <button
              type="button"
              key={account}
              className={email === account ? "account selected" : "account"}
              onClick={() => setEmail(account)}
            >
              <code>{account}</code>
              <small>{role}</small>
            </button>
          ))}
        </div>
        <p className="hint">Inni lekarze: katarzyna@demo.pl, tomasz@demo.pl, magdalena@demo.pl, adam@demo.pl, joanna@demo.pl, marek@demo.pl.</p>
      </form>
    </div>
  );
}

function Notifications({ token }) {
  const [items, setItems] = useState([]);

  useEffect(() => {
    let stopped = false;
    async function load() {
      try {
        const data = await api("/api/notifications", { token });
        if (!stopped) setItems(data);
      } catch {
        if (!stopped) setItems([]);
      }
    }
    load();
    const timer = setInterval(load, 2000);
    return () => {
      stopped = true;
      clearInterval(timer);
    };
  }, [token]);

  return (
    <aside className="panel sticky stack">
      <h2>Powiadomienia z kolejki</h2>
      <p className="hint">Wpis pojawia się, gdy RabbitMQ dostarczy zdarzenie. Ekran rezerwacji na to nie czeka.</p>
      {items.length === 0 && <p>Brak zdarzeń.</p>}
      {items.map((item, index) => (
        <article className="notice" key={`${item.receivedAt}-${index}`}>
          <time>{when(item.receivedAt)}</time>
          {item.summary}
        </article>
      ))}
    </aside>
  );
}

function PatientDesk({ session }) {
  const [doctors, setDoctors] = useState([]);
  const [selectedId, setSelectedId] = useState("");
  const [slots, setSlots] = useState([]);
  const [visits, setVisits] = useState([]);
  const [history, setHistory] = useState([]);
  const [query, setQuery] = useState("");
  const [specialization, setSpecialization] = useState("");
  const [city, setCity] = useState("");
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");

  async function reload(keepId = selectedId) {
    const [doctorRows, visitRows, recordRows] = await Promise.all([
      api("/api/doctors", { token: session.token }),
      api("/api/appointments", { token: session.token }),
      api("/api/records/mine", { token: session.token })
    ]);
    setDoctors(doctorRows);
    setVisits(visitRows);
    setHistory(recordRows);
    if (keepId) setSlots(await api(`/api/doctors/${keepId}/slots`, { token: session.token }));
  }

  useEffect(() => {
    reload("").catch((reason) => setError(reason.message));
  }, []);

  async function openDoctor(id) {
    setSelectedId(id);
    setError("");
    setMessage("");
    setSlots(await api(`/api/doctors/${id}/slots`, { token: session.token }));
  }

  async function book(slotId) {
    setError("");
    setMessage("");
    try {
      await api("/api/appointments", { token: session.token, method: "POST", body: { slotId } });
      setMessage("Wizyta zapisana. Powiadomienie dojdzie osobno, z kolejki.");
      await reload(selectedId);
      document.getElementById("moje-wizyty")?.scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (reason) {
      setError(reason.message);
      requestAnimationFrame(() => document.querySelector("#umow .error")?.scrollIntoView({ block: "center" }));
    }
  }

  async function cancel(id) {
    setError("");
    await api(`/api/appointments/${id}/cancel`, { token: session.token, method: "POST" });
    setMessage("Wizyta anulowana, termin wrócił do grafiku.");
    await reload(selectedId);
  }

  const specializations = useMemo(
    () => [...new Set(doctors.map((doctor) => doctor.specialization))].sort((a, b) => a.localeCompare(b, "pl")),
    [doctors]
  );
  const cities = useMemo(
    () => [...new Set(doctors.map((doctor) => doctor.city))].sort((a, b) => a.localeCompare(b, "pl")),
    [doctors]
  );
  const visible = doctors
    .filter((doctor) => {
      const haystack = fold(`${doctor.fullName} ${doctor.title} ${doctor.specialization} ${doctor.city} ${doctor.clinicName}`);
      const matchesQuery = !query || haystack.includes(fold(query));
      return matchesQuery && (!specialization || doctor.specialization === specialization) && (!city || doctor.city === city);
    })
    .sort((a, b) => rankDoctor(a.fullName) - rankDoctor(b.fullName) || a.fullName.localeCompare(b.fullName, "pl"));
  const selected = doctors.find((doctor) => doctor.id === selectedId);
  const upcoming = visits.filter((visit) => visit.status === "Scheduled");
  const earlier = visits.filter((visit) => visit.status !== "Scheduled");

  return (
    <>
      <section className="panel stack" id="umow">
        {!selected && (
          <div className="hero">
            <h2>Umów wizytę</h2>
            <p className="lede">Wybierz specjalizację, miasto albo lekarza. Godziny przyjęć są na karcie, a terminy biorą się tylko z tych godzin.</p>
            <input className="search" placeholder="Nazwisko, specjalizacja lub miasto" value={query} onChange={(event) => setQuery(event.target.value)} />
            <div className="filters">
              <p>Specjalizacja</p>
              <div className="chip-row" style={{ flexWrap: "wrap" }}>
                <button type="button" className={specialization ? "chip" : "chip on"} onClick={() => setSpecialization("")}>Wszystkie</button>
                {specializations.map((item) => (
                  <button type="button" key={item} className={specialization === item ? "chip on" : "chip"} onClick={() => setSpecialization(item)}>{item}</button>
                ))}
              </div>
            </div>
            <div className="filters">
              <p>Miasto</p>
              <div className="chip-row" style={{ flexWrap: "wrap" }}>
                <button type="button" className={city ? "chip" : "chip on"} onClick={() => setCity("")}>Wszystkie</button>
                {cities.map((item) => (
                  <button type="button" key={item} className={city === item ? "chip on" : "chip"} onClick={() => setCity(item)}>{item}</button>
                ))}
              </div>
            </div>
            <p className="hint">{doctorsLabel(visible.length)}</p>
            <div className="cards">
              {visible.map((doctor) => (
                <button type="button" className="doctor-card" key={doctor.id} onClick={() => openDoctor(doctor.id)}>
                  <span className="avatar" style={{ background: avatarColor(doctor.fullName) }}>{initials(doctor.fullName)}</span>
                  <span>
                    <strong>{doctor.title} {doctor.fullName}</strong>
                    <span className="spec">{doctor.specialization}</span>
                    <span className="meta">{doctor.city} · {doctor.hoursLabel}</span>
                    <span className="meta">{doctor.nextFreeAt ? `Najbliższy wolny: ${when(doctor.nextFreeAt)}` : "Brak wolnego terminu"}</span>
                  </span>
                </button>
              ))}
            </div>
            {visible.length === 0 && <p>Nie ma lekarza dla tych kryteriów.</p>}
          </div>
        )}

        {selected && (
          <div className="stack">
            <button type="button" className="secondary back" onClick={() => { setSelectedId(""); setSlots([]); }}>Wróć do listy</button>
            <div className="profile-head">
              <span className="avatar lg" style={{ background: avatarColor(selected.fullName) }}>{initials(selected.fullName)}</span>
              <div className="profile-copy">
                <p className="kicker">{selected.specialization}</p>
                <h2>{selected.title} {selected.fullName}</h2>
                <p className="lede">{selected.clinicName}, {selected.street}, {selected.city}</p>
              </div>
            </div>
            <p>{selected.bio}</p>
            <div className="facts">
              <div className="fact"><span>Godziny</span>{selected.hoursLabel}</div>
              <div className="fact"><span>Wizyta</span>30 minut</div>
              <div className="fact"><span>Najbliższy wolny</span>{selected.nextFreeAt ? when(selected.nextFreeAt) : "brak"}</div>
            </div>
            {message && <p className="ok">{message}</p>}
            {error && <p className="error">{error}</p>}
            <div className="days">
              {groupByDay(slots, (slot) => slot.startsAt).map(([day, daySlots]) => (
                <div className="day-col" key={day}>
                  <h3>{day}</h3>
                  {daySlots.map((slot) => slot.isBooked ? (
                    <button type="button" className="time-btn busy" key={slot.slotId} onClick={() => book(slot.slotId)}>
                      {timeOnly(slot.startsAt)}
                      <span>Zajęty — pokaż odmowę</span>
                    </button>
                  ) : (
                    <button type="button" className="time-btn free" key={slot.slotId} onClick={() => book(slot.slotId)}>
                      {timeOnly(slot.startsAt)}
                      <small>Rezerwuj</small>
                    </button>
                  ))}
                </div>
              ))}
            </div>
            {slots.length === 0 && <p>Brak terminów w najbliższych dniach.</p>}
          </div>
        )}
        {!selected && message && <p className="ok">{message}</p>}
        {!selected && error && <p className="error">{error}</p>}
      </section>

      <section className="panel stack" id="moje-wizyty">
        <h2>Moje wizyty</h2>
        {upcoming.length === 0 && earlier.length === 0 && <p>Brak wizyt.</p>}
        {upcoming.map((visit) => (
          <VisitCard key={visit.id} visit={visit} onCancel={cancel} />
        ))}
        {earlier.length > 0 && <h3>Wcześniejsze</h3>}
        {earlier.map((visit) => (
          <VisitCard key={visit.id} visit={visit} />
        ))}
      </section>

      <section className="panel stack" id="kartoteka">
        <h2>Kartoteka</h2>
        <p className="hint">Diagnoza i zalecenia pojawiają się tylko po wizycie zakończonej przez lekarza.</p>
        {history.length === 0 && <p>Po zakończonej wizycie pojawią się tu diagnoza i zalecenia.</p>}
        {history.map((record) => (
          <article className="record" key={record.appointmentId}>
            <strong>{when(record.startsAt)} — {record.doctorName}</strong>
            <span className="quiet">{record.specialization}</span>
            <div>Diagnoza: {record.diagnosis}</div>
            <div>Zalecenia: {record.recommendations}</div>
          </article>
        ))}
      </section>
    </>
  );
}

function VisitCard({ visit, onCancel }) {
  return (
    <article className="visit">
      <div className="row">
        <strong>{when(visit.startsAt)}</strong>
        <span className={`badge ${visit.status}`}>{STATUS[visit.status] || visit.status}</span>
      </div>
      <div>{visit.doctorName}, {visit.specialization}</div>
      {visit.status === "Completed" && <div>Diagnoza: {visit.diagnosis}. Zalecenia: {visit.recommendations}</div>}
      {visit.status === "Scheduled" && onCancel && <button className="danger" onClick={() => onCancel(visit.id)}>Anuluj</button>}
    </article>
  );
}

function DoctorDesk({ session }) {
  const [visits, setVisits] = useState([]);
  const [slots, setSlots] = useState([]);
  const [profile, setProfile] = useState(null);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");

  async function reload() {
    const [visitRows, doctorRows] = await Promise.all([
      api("/api/appointments", { token: session.token }),
      api("/api/doctors", { token: session.token })
    ]);
    setVisits(visitRows);
    setProfile(doctorRows.find((doctor) => doctor.id === session.doctorId) || null);
    if (session.doctorId) {
      setSlots(await api(`/api/doctors/${session.doctorId}/slots`, { token: session.token }));
    }
  }

  useEffect(() => {
    reload().catch((reason) => setError(reason.message));
  }, []);

  async function complete(id, diagnosis, recommendations) {
    setError("");
    setMessage("");
    try {
      await api(`/api/appointments/${id}/complete`, {
        token: session.token,
        method: "POST",
        body: { diagnosis, recommendations }
      });
      setMessage("Wizyta zakończona, wpis trafił do kartoteki.");
      await reload();
    } catch (reason) {
      setError(reason.message);
    }
  }

  async function act(id, action) {
    setError("");
    await api(`/api/appointments/${id}/${action}`, { token: session.token, method: "POST" });
    setMessage(action === "cancel" ? "Wizyta anulowana." : "Oznaczono nieobecność. Termin zostaje zajęty.");
    await reload();
  }

  const visitById = new Map(visits.map((visit) => [visit.id, visit]));
  const shown = new Set();

  return (
    <section className="panel stack">
      <h2>Kalendarz wizyt</h2>
      <p className="lede">
        {profile ? `${profile.title} ${profile.fullName}, ${profile.specialization}, ${profile.hoursLabel}. ` : ""}
        Widzisz wyłącznie własne wizyty.
      </p>
      {message && <p className="ok">{message}</p>}
      {error && <p className="error">{error}</p>}
      {groupByDay(slots, (slot) => slot.startsAt).map(([day, daySlots]) => (
        <div className="day-block" key={day}>
          <h3>{day}</h3>
          {daySlots.map((slot) => {
            const visit = slot.appointmentId ? visitById.get(slot.appointmentId) : null;
            if (!visit) {
              return <span className="free-chip" key={slot.slotId}>{timeOnly(slot.startsAt)} wolny</span>;
            }
            shown.add(visit.id);
            return <VisitEditor key={visit.id} visit={visit} onComplete={complete} onAct={act} />;
          })}
        </div>
      ))}
      {visits.filter((visit) => !shown.has(visit.id)).length > 0 && <h3>Wcześniejsze i spoza grafiku</h3>}
      {visits.filter((visit) => !shown.has(visit.id)).map((visit) => (
        <VisitEditor key={visit.id} visit={visit} onComplete={complete} onAct={act} />
      ))}
      {visits.length === 0 && slots.every((slot) => !slot.isBooked) && <p>Brak umówionych wizyt. Wolne terminy są w grafiku powyżej.</p>}
    </section>
  );
}

function VisitEditor({ visit, onComplete, onAct }) {
  const [diagnosis, setDiagnosis] = useState("");
  const [recommendations, setRecommendations] = useState("");

  return (
    <article className="visit">
      <div className="row">
        <strong>{when(visit.startsAt)} — {visit.patientName}</strong>
        <span className={`badge ${visit.status}`}>{STATUS[visit.status] || visit.status}</span>
      </div>
      <div className="quiet">{visit.specialization}</div>
      {visit.status === "Completed" && <div>Diagnoza: {visit.diagnosis}. Zalecenia: {visit.recommendations}</div>}
      {visit.status === "Scheduled" && (
        <>
          <input placeholder="Diagnoza" value={diagnosis} onChange={(event) => setDiagnosis(event.target.value)} />
          <textarea placeholder="Zalecenia" value={recommendations} onChange={(event) => setRecommendations(event.target.value)} />
          <div className="row">
            <button className="primary" onClick={() => onComplete(visit.id, diagnosis, recommendations)}>Zakończ i zapisz kartotekę</button>
            <button className="secondary" onClick={() => onAct(visit.id, "no-show")}>Nieobecność</button>
            <button className="danger" onClick={() => onAct(visit.id, "cancel")}>Anuluj</button>
          </div>
        </>
      )}
    </article>
  );
}

function ReceptionDesk({ session }) {
  const [visits, setVisits] = useState([]);
  const [query, setQuery] = useState("");
  const [status, setStatus] = useState("");
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");
  const [history, setHistory] = useState(null);

  async function reload() {
    setVisits(await api("/api/appointments", { token: session.token }));
  }

  useEffect(() => {
    reload().catch((reason) => setError(reason.message));
  }, []);

  async function act(id, action) {
    setError("");
    setMessage("");
    try {
      await api(`/api/appointments/${id}/${action}`, { token: session.token, method: "POST" });
      setMessage(action === "cancel" ? "Wizyta anulowana, termin wrócił do grafiku." : "Oznaczono nieobecność.");
      await reload();
    } catch (reason) {
      setError(reason.message);
    }
  }

  async function openHistory(visit) {
    setError("");
    try {
      const rows = await api(`/api/records?patientId=${visit.patientId}`, { token: session.token });
      setHistory({ name: visit.patientName, rows });
    } catch (reason) {
      setError(reason.message);
    }
  }

  const visible = visits.filter((visit) => {
    const haystack = fold(`${visit.patientName} ${visit.doctorName} ${visit.specialization}`);
    return (!query || haystack.includes(fold(query))) && (!status || visit.status === status);
  });
  const scheduled = visits.filter((visit) => visit.status === "Scheduled").length;

  return (
    <section className="panel stack">
      <h2>Wizyty przychodni</h2>
      <p className="lede">Recepcja widzi wizyty wszystkich lekarzy. Możesz anulować termin albo oznaczyć nieobecność. Diagnozę zapisuje lekarz.</p>
      <div className="stats">
        <div className="stat"><b>{visits.length}</b>wszystkie</div>
        <div className="stat"><b>{scheduled}</b>zaplanowane</div>
      </div>
      <input placeholder="Pacjent, lekarz albo specjalizacja" value={query} onChange={(event) => setQuery(event.target.value)} />
      <select value={status} onChange={(event) => setStatus(event.target.value)}>
        <option value="">Wszystkie statusy</option>
        {Object.entries(STATUS).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
      </select>
      {message && <p className="ok">{message}</p>}
      {error && <p className="error">{error}</p>}
      {visible.map((visit) => (
        <article className="visit" key={visit.id}>
          <div className="row">
            <strong>{when(visit.startsAt)}</strong>
            <span className={`badge ${visit.status}`}>{STATUS[visit.status] || visit.status}</span>
          </div>
          <div>{visit.patientName} u {visit.doctorName}</div>
          <div className="quiet">{visit.specialization}</div>
          {visit.diagnosis && <div>Diagnoza: {visit.diagnosis}</div>}
          <div className="row">
            {visit.status === "Scheduled" && (
              <>
                <button className="secondary" onClick={() => act(visit.id, "no-show")}>Nieobecność</button>
                <button className="danger" onClick={() => act(visit.id, "cancel")}>Anuluj</button>
              </>
            )}
            <button className="secondary" onClick={() => openHistory(visit)}>Kartoteka pacjenta</button>
          </div>
        </article>
      ))}
      {visible.length === 0 && <p>Brak wizyt dla tego filtra.</p>}
      {history && (
        <div className="stack">
          <h3>Kartoteka: {history.name}</h3>
          {history.rows.length === 0 && <p>Brak zakończonych wizyt.</p>}
          {history.rows.map((record) => (
            <article className="record" key={record.appointmentId}>
              <strong>{when(record.startsAt)} — {record.doctorName}</strong>
              <div>Diagnoza: {record.diagnosis}</div>
              <div>Zalecenia: {record.recommendations}</div>
            </article>
          ))}
        </div>
      )}
    </section>
  );
}
