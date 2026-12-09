import { useEffect, useMemo, useRef, useState } from "react";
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
  const [page, setPage] = useState("search");
  const [menuOpen, setMenuOpen] = useState(false);

  function updateSession(next) {
    sessionStorage.setItem("przychodnia", JSON.stringify(next));
    setSession(next);
  }

  function login(next) {
    updateSession(next);
    setPage("search");
    setMenuOpen(false);
  }

  function logout() {
    sessionStorage.removeItem("przychodnia");
    setSession(null);
    setMenuOpen(false);
  }

  function home() {
    setPage("search");
    setMenuOpen(false);
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  function openPage(next) {
    setPage(next);
    setMenuOpen(false);
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  if (!session) return <Login onSuccess={login} />;

  return (
    <>
      <header className="topbar">
        <button type="button" className="brand-btn" onClick={home}>
          <span className="mark" aria-hidden="true">+</span>
          <div>
            <strong>Przychodnia</strong>
            <p>{ROLE[session.role] || session.role}</p>
          </div>
        </button>
        <div className="who">
          {session.role === "Patient" ? (
            <div className="menu-wrap">
              <button type="button" className="who-btn" aria-expanded={menuOpen} onClick={() => setMenuOpen((open) => !open)}>
                <Avatar name={session.fullName} photo={session.avatarData} />
                <span>{session.fullName}</span>
              </button>
              {menuOpen && (
                <div className="menu" role="menu">
                  <button type="button" onClick={() => openPage("profile")}>Mój profil</button>
                  <button type="button" onClick={() => openPage("records")}>Kartoteka</button>
                  <button type="button" onClick={() => openPage("saved")}>Zapisani specjaliści</button>
                </div>
              )}
            </div>
          ) : (
            <>
              <Avatar name={session.fullName} photo={session.avatarData} />
              <span>{session.fullName}</span>
            </>
          )}
          <button className="secondary" onClick={logout}>Wyloguj</button>
        </div>
      </header>
      <main className="layout">
        <section className="stack">
          {session.role === "Patient" && <PatientDesk session={session} onSession={updateSession} page={page} onPage={openPage} />}
          {session.role === "Doctor" && <DoctorDesk session={session} onSession={updateSession} />}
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

function Avatar({ name, photo, large }) {
  const className = large ? "avatar lg" : "avatar";
  if (photo) return <img className={className} src={photo} alt="" />;
  return <span className={className} style={{ background: avatarColor(name || "?") }}>{initials(name || "?")}</span>;
}

const WEEKDAYS = [
  ["Monday", "Poniedziałek"],
  ["Tuesday", "Wtorek"],
  ["Wednesday", "Środa"],
  ["Thursday", "Czwartek"],
  ["Friday", "Piątek"],
  ["Saturday", "Sobota"],
  ["Sunday", "Niedziela"]
];

function weekKey(iso) {
  const parts = new Intl.DateTimeFormat("en-CA", { timeZone: "Europe/Warsaw", year: "numeric", month: "2-digit", day: "2-digit" }).format(new Date(iso));
  const [year, month, day] = parts.split("-").map(Number);
  const date = new Date(Date.UTC(year, month - 1, day));
  const weekday = date.getUTCDay();
  date.setUTCDate(date.getUTCDate() + (weekday === 0 ? -6 : 1 - weekday));
  return date.toISOString().slice(0, 10);
}

function weekLabel(key) {
  const start = new Date(`${key}T12:00:00Z`);
  const end = new Date(start);
  end.setUTCDate(end.getUTCDate() + 6);
  const format = new Intl.DateTimeFormat("pl-PL", { day: "numeric", month: "long", timeZone: "UTC" });
  return `${format.format(start)} – ${format.format(end)}`;
}

function zloty(value) {
  const amount = Number(value || 0);
  return `${new Intl.NumberFormat("pl-PL", { maximumFractionDigits: 0 }).format(amount)} zł`;
}

function warsawDate(iso) {
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Europe/Warsaw",
    year: "numeric",
    month: "2-digit",
    day: "2-digit"
  }).format(new Date(iso));
  const [year, month, day] = parts.split("-").map(Number);
  return { year, month, day, key: parts };
}

function monthTitle(year, month) {
  return new Intl.DateTimeFormat("pl-PL", { month: "long", year: "numeric", timeZone: "UTC" })
    .format(new Date(Date.UTC(year, month - 1, 1, 12)));
}

function shiftMonth(year, month, delta) {
  const date = new Date(Date.UTC(year, month - 1 + delta, 1));
  return { year: date.getUTCFullYear(), month: date.getUTCMonth() + 1 };
}

function WeekColumns({ weekSlots, renderSlot }) {
  return (
    <div className="days">
      {groupByDay(weekSlots, (slot) => slot.startsAt).map(([day, daySlots]) => (
        <div className="day-col" key={day}>
          <h3>{day}</h3>
          {daySlots.map(renderSlot)}
        </div>
      ))}
    </div>
  );
}

function ScheduleView({ slots, renderSlot }) {
  const [stage, setStage] = useState("week");
  const today = warsawDate(new Date().toISOString());
  const [cursor, setCursor] = useState({ year: today.year, month: today.month });
  const [selectedKey, setSelectedKey] = useState(null);
  useEffect(() => {
    if (stage === "calendar" && selectedKey) {
      document.getElementById("cal-day")?.scrollIntoView({ block: "nearest" });
    }
  }, [stage, selectedKey]);
  const weeks = useMemo(() => {
    const groups = new Map();
    for (const slot of slots) {
      const key = weekKey(slot.startsAt);
      if (!groups.has(key)) groups.set(key, []);
      groups.get(key).push(slot);
    }
    return [...groups.entries()].sort((left, right) => left[0].localeCompare(right[0]));
  }, [slots]);
  const monthWeeks = weeks.filter(([, weekSlots]) => weekSlots.some((slot) => {
    const date = warsawDate(slot.startsAt);
    return date.year === today.year && date.month === today.month;
  }));
  const byDay = useMemo(() => {
    const groups = new Map();
    for (const slot of slots) {
      const key = warsawDate(slot.startsAt).key;
      if (!groups.has(key)) groups.set(key, []);
      groups.get(key).push(slot);
    }
    return groups;
  }, [slots]);

  if (slots.length === 0) return <p>Brak terminów w najbliższym roku.</p>;

  if (stage === "calendar") {
    const max = shiftMonth(today.year, today.month, 12);
    const cursorIndex = cursor.year * 12 + cursor.month;
    const todayIndex = today.year * 12 + today.month;
    const maxIndex = max.year * 12 + max.month;
    const first = new Date(Date.UTC(cursor.year, cursor.month - 1, 1));
    const pad = (first.getUTCDay() + 6) % 7;
    const days = new Date(Date.UTC(cursor.year, cursor.month, 0)).getUTCDate();
    const cells = [...Array(pad).fill(null), ...Array.from({ length: days }, (_, index) => index + 1)];
    const selected = selectedKey ? byDay.get(selectedKey) || [] : [];

    return (
      <div className="week-block">
        <div className="row cal-nav">
          <button type="button" className="secondary" disabled={cursorIndex <= todayIndex} onClick={() => setCursor(shiftMonth(cursor.year, cursor.month, -1))}>Poprzedni</button>
          <h3>{monthTitle(cursor.year, cursor.month)}</h3>
          <button type="button" className="secondary" disabled={cursorIndex >= maxIndex} onClick={() => setCursor(shiftMonth(cursor.year, cursor.month, 1))}>Następny</button>
        </div>
        <div className="cal-grid">
          {["Pn", "Wt", "Śr", "Cz", "Pt", "So", "Nd"].map((name) => <div className="cal-head" key={name}>{name}</div>)}
          {cells.map((day, index) => {
            if (!day) return <div className="cal-day empty" key={`empty-${index}`} />;
            const key = `${cursor.year}-${String(cursor.month).padStart(2, "0")}-${String(day).padStart(2, "0")}`;
            const daySlots = byDay.get(key) || [];
            const open = daySlots.some((slot) => !slot.isBooked && !slot.isHeld && !slot.isClosed);
            return (
              <button
                type="button"
                key={key}
                className={`cal-day${daySlots.length ? " has" : ""}${open ? " open" : ""}${selectedKey === key ? " on" : ""}`}
                disabled={daySlots.length === 0}
                onClick={() => setSelectedKey(key)}
              >
                <b>{day}</b>
                {daySlots.length > 0 && <small>{open ? "wolne" : "zajęte"}</small>}
              </button>
            );
          })}
        </div>
        {selectedKey && (
          <div className="day-col" id="cal-day">
            <h3>{new Date(`${selectedKey}T12:00:00Z`).toLocaleDateString("pl-PL", { weekday: "long", day: "numeric", month: "long", timeZone: "UTC" })}</h3>
            {selected.map(renderSlot)}
          </div>
        )}
        <button type="button" className="secondary" onClick={() => setStage("week")}>Zwiń do tygodnia</button>
      </div>
    );
  }

  const visible = stage === "week" ? weeks.slice(0, 1) : monthWeeks;
  return (
    <div className="week-block">
      {stage === "month" && <h3 className="cal-title">{monthTitle(today.year, today.month)}</h3>}
      {visible.map(([key, weekSlots], index) => {
        const shown = stage === "month"
          ? weekSlots.filter((slot) => {
            const date = warsawDate(slot.startsAt);
            return date.year === today.year && date.month === today.month;
          })
          : weekSlots;
        if (shown.length === 0) return null;
        return (
          <div className="week" key={key}>
            <h3>{stage === "week" ? "Najbliższy tydzień" : `Tydzień ${index + 1}`} · {weekLabel(key)}</h3>
            <WeekColumns weekSlots={shown} renderSlot={renderSlot} />
          </div>
        );
      })}
      {visible.length === 0 && <p>W tym miesiącu nie ma już terminów.</p>}
      {stage === "week" && (
        <button type="button" className="secondary" onClick={() => setStage("month")}>Pokaż miesiąc</button>
      )}
      {stage === "month" && (
        <div className="row">
          <button type="button" className="secondary" onClick={() => setStage("calendar")}>Otwórz kalendarz</button>
          <button type="button" className="secondary" onClick={() => setStage("week")}>Zwiń do tygodnia</button>
        </div>
      )}
    </div>
  );
}

function Remaining({ until, onDone }) {
  const [now, setNow] = useState(Date.now());
  const finished = useRef(false);

  useEffect(() => {
    const timer = setInterval(() => {
      const next = Date.now();
      setNow(next);
      if (!finished.current && new Date(until).getTime() <= next) {
        finished.current = true;
        onDone?.();
      }
    }, 1000);
    return () => clearInterval(timer);
  }, [until, onDone]);

  const left = new Date(until).getTime() - now;
  return left > 0 ? formatLeft(left) : "0:00";
}

function readPhoto(file) {
  return new Promise((resolve, reject) => {
    const image = new Image();
    const url = URL.createObjectURL(file);
    image.onload = () => {
      const size = 160;
      const canvas = document.createElement("canvas");
      canvas.width = size;
      canvas.height = size;
      const context = canvas.getContext("2d");
      const scale = Math.max(size / image.width, size / image.height);
      const width = image.width * scale;
      const height = image.height * scale;
      context.drawImage(image, (size - width) / 2, (size - height) / 2, width, height);
      URL.revokeObjectURL(url);
      resolve(canvas.toDataURL("image/jpeg", 0.82));
    };
    image.onerror = () => {
      URL.revokeObjectURL(url);
      reject(new Error("Nie udało się odczytać zdjęcia."));
    };
    image.src = url;
  });
}

function formatLeft(ms) {
  const total = Math.max(0, Math.ceil(ms / 1000));
  return `${String(Math.floor(total / 60)).padStart(2, "0")}:${String(total % 60).padStart(2, "0")}`;
}

const MONTHS = ["styczeń", "luty", "marzec", "kwiecień", "maj", "czerwiec", "lipiec", "sierpień", "wrzesień", "październik", "listopad", "grudzień"];
const BIRTH_YEARS = Array.from({ length: new Date().getFullYear() - 1899 }, (_, index) => new Date().getFullYear() - index);

function splitName(fullName) {
  const parts = (fullName || "").trim().split(/\s+/).filter(Boolean);
  return { firstName: parts[0] || "", lastName: parts.slice(1).join(" ") };
}

function birthParts(value) {
  if (!value) return { birthDay: "", birthMonth: "", birthYear: "" };
  const [year, month, day] = String(value).slice(0, 10).split("-");
  return { birthDay: String(Number(day)), birthMonth: String(Number(month)), birthYear: year };
}

function birthIso(form) {
  const day = form.birthDay;
  const month = form.birthMonth;
  const year = form.birthYear;
  if (!day && !month && !year) return null;
  if (!day || !month || !year) throw new Error("Uzupełnij dzień, miesiąc i rok urodzenia.");
  const date = new Date(Date.UTC(Number(year), Number(month) - 1, Number(day)));
  if (date.getUTCFullYear() !== Number(year) || date.getUTCMonth() !== Number(month) - 1 || date.getUTCDate() !== Number(day)) {
    throw new Error("Taka data urodzenia nie istnieje.");
  }
  const today = new Date();
  const todayKey = today.getFullYear() * 10000 + (today.getMonth() + 1) * 100 + today.getDate();
  if (Number(year) * 10000 + Number(month) * 100 + Number(day) > todayKey) {
    throw new Error("Data urodzenia nie może być z przyszłości.");
  }
  return `${year}-${String(month).padStart(2, "0")}-${String(day).padStart(2, "0")}`;
}

function patientAccount(form) {
  const firstName = (form.firstName || "").trim();
  const lastName = (form.lastName || "").trim();
  if (!firstName || !lastName) throw new Error("Imię i nazwisko są wymagane.");
  if (!(form.email || "").trim()) throw new Error("E-mail jest wymagany.");
  return {
    fullName: `${firstName} ${lastName}`,
    firstName,
    lastName,
    phone: form.phone || "",
    avatarData: form.avatarData ?? null,
    email: form.email.trim(),
    newPassword: (form.newPassword || "").trim() ? form.newPassword : null,
    dateOfBirth: birthIso(form)
  };
}

function ProfileEditor({ token, role, onSaved, onHoursSaved }) {
  const [form, setForm] = useState(null);
  const [hours, setHours] = useState([]);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");

  useEffect(() => {
    api("/api/me", { token }).then((profile) => {
      setForm({ ...profile, ...splitName(profile.fullName), ...birthParts(profile.dateOfBirth), newPassword: "" });
      const byDay = Object.fromEntries((profile.hours || []).map((hour) => [hour.day, hour]));
      setHours(WEEKDAYS.map(([day]) => ({
        day,
        enabled: Boolean(byDay[day]),
        start: byDay[day]?.start || "08:00",
        end: byDay[day]?.end || "16:00"
      })));
    }).catch((reason) => setError(reason.message));
  }, [token]);

  function setField(name, value) {
    setForm((current) => ({ ...current, [name]: value }));
  }

  async function onPhoto(event) {
    const file = event.target.files?.[0];
    if (!file) return;
    try {
      setField("avatarData", await readPhoto(file));
    } catch (reason) {
      setError(reason.message);
    }
  }

  async function saveProfile(event) {
    event.preventDefault();
    setError("");
    setMessage("");
    try {
      const body = role === "Patient" ? patientAccount(form) : form;
      await api("/api/me", { token, method: "PUT", body });
      const saved = role === "Patient"
        ? {
          ...form,
          fullName: `${form.firstName.trim()} ${form.lastName.trim()}`,
          email: form.email.trim().toLowerCase(),
          newPassword: "",
          dateOfBirth: birthIso(form)
        }
        : form;
      setForm(saved);
      onSaved?.(saved);
      setMessage(role === "Patient" && form.newPassword.trim()
        ? "Profil zapisany. Nowe hasło zadziała przy następnym logowaniu."
        : "Profil zapisany.");
    } catch (reason) {
      setError(reason.message);
    }
  }

  async function saveHours() {
    setError("");
    setMessage("");
    const body = hours.filter((hour) => hour.enabled).map((hour) => ({ day: hour.day, start: hour.start, end: hour.end }));
    try {
      await api("/api/me/hours", { token, method: "PUT", body });
      onHoursSaved?.();
      setMessage("Grafik zapisany. Wolne terminy na rok zostały ułożone od nowa.");
    } catch (reason) {
      setError(reason.message);
    }
  }

  if (!form) return <p>{error || "Wczytuję profil…"}</p>;

  return (
    <div className="stack">
      <form className="stack" onSubmit={saveProfile}>
        <div className="profile-head">
          <Avatar name={role === "Patient" ? `${form.firstName || ""} ${form.lastName || ""}`.trim() : form.fullName} photo={form.avatarData} large />
          <label className="photo-btn">
            Zmień zdjęcie
            <input type="file" accept="image/*" onChange={onPhoto} />
          </label>
        </div>
        {role === "Patient" ? (
          <>
            <p className="hint">Pola oznaczone * są wymagane.</p>
            <div className="account-grid">
              <label>
                <span>Imię <span className="req">*</span></span>
                <input required value={form.firstName || ""} onChange={(event) => setField("firstName", event.target.value)} />
              </label>
              <label>
                <span>Nazwisko <span className="req">*</span></span>
                <input required value={form.lastName || ""} onChange={(event) => setField("lastName", event.target.value)} />
              </label>
            </div>
            <fieldset className="birth">
              <legend>Data urodzenia</legend>
              <div className="birth-row">
                <label>
                  <span>Dzień</span>
                  <select value={form.birthDay || ""} onChange={(event) => setField("birthDay", event.target.value)}>
                    <option value="">—</option>
                    {Array.from({ length: 31 }, (_, index) => index + 1).map((day) => <option key={day} value={day}>{day}</option>)}
                  </select>
                </label>
                <label>
                  <span>Miesiąc</span>
                  <select value={form.birthMonth || ""} onChange={(event) => setField("birthMonth", event.target.value)}>
                    <option value="">—</option>
                    {MONTHS.map((name, index) => <option key={name} value={index + 1}>{name}</option>)}
                  </select>
                </label>
                <label>
                  <span>Rok</span>
                  <select value={form.birthYear || ""} onChange={(event) => setField("birthYear", event.target.value)}>
                    <option value="">—</option>
                    {BIRTH_YEARS.map((year) => <option key={year} value={year}>{year}</option>)}
                  </select>
                </label>
              </div>
            </fieldset>
            <label>
              <span>Hasło</span>
              <input type="password" autoComplete="new-password" value={form.newPassword || ""} placeholder="Nowe hasło" onChange={(event) => setField("newPassword", event.target.value)} />
            </label>
            <p className="hint">Wpisz nowe hasło, aby je zmienić. Puste pole zostawia dotychczasowe.</p>
            <label>
              <span>Telefon</span>
              <input value={form.phone || ""} onChange={(event) => setField("phone", event.target.value)} />
            </label>
            <label>
              <span>E-mail <span className="req">*</span></span>
              <input type="email" required autoComplete="email" value={form.email || ""} onChange={(event) => setField("email", event.target.value)} />
            </label>
          </>
        ) : (
          <label>Imię i nazwisko<input value={form.fullName || ""} onChange={(event) => setField("fullName", event.target.value)} /></label>
        )}
        {role === "Doctor" && (
          <>
            <label>Tytuł<input value={form.title || ""} onChange={(event) => setField("title", event.target.value)} /></label>
            <label>Specjalizacja<input value={form.specialization || ""} onChange={(event) => setField("specialization", event.target.value)} /></label>
            <label>Miasto<input value={form.city || ""} onChange={(event) => setField("city", event.target.value)} /></label>
            <label>Przychodnia<input value={form.clinicName || ""} onChange={(event) => setField("clinicName", event.target.value)} /></label>
            <label>Ulica<input value={form.street || ""} onChange={(event) => setField("street", event.target.value)} /></label>
            <label>O mnie<textarea value={form.bio || ""} onChange={(event) => setField("bio", event.target.value)} /></label>
          </>
        )}
        {message && <p className="ok">{message}</p>}
        {error && <p className="error">{error}</p>}
        <button className="primary" type="submit">Zapisz profil</button>
      </form>
      {role === "Doctor" && (
        <div className="stack">
          <h3>Grafik przyjęć</h3>
          <p className="hint">Zaznacz dni i godziny. Wolne terminy na najbliższy rok ułożą się co 30 minut. Umówione wizyty zostają.</p>
          <div className="hours-grid">
            {hours.map((hour, index) => (
              <div className="hours-row" key={hour.day}>
                <label className="check">
                  <input type="checkbox" checked={hour.enabled} onChange={(event) => {
                    const next = [...hours];
                    next[index] = { ...hour, enabled: event.target.checked };
                    setHours(next);
                  }} />
                  {WEEKDAYS.find(([day]) => day === hour.day)?.[1]}
                </label>
                <input type="time" value={hour.start} disabled={!hour.enabled} onChange={(event) => {
                  const next = [...hours];
                  next[index] = { ...hour, start: event.target.value };
                  setHours(next);
                }} />
                <input type="time" value={hour.end} disabled={!hour.enabled} onChange={(event) => {
                  const next = [...hours];
                  next[index] = { ...hour, end: event.target.value };
                  setHours(next);
                }} />
              </div>
            ))}
          </div>
          <button className="secondary" type="button" onClick={saveHours}>Zapisz grafik</button>
        </div>
      )}
    </div>
  );
}

function PaymentScreen({ payment, token, onPaid, onLeave }) {
  const [left, setLeft] = useState(() => new Date(payment.heldUntil).getTime() - Date.now());
  const [card, setCard] = useState("");
  const [expiry, setExpiry] = useState("");
  const [cvc, setCvc] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const leaveRef = useRef(onLeave);
  leaveRef.current = onLeave;

  useEffect(() => {
    document.getElementById("platnosc")?.scrollIntoView({ behavior: "smooth", block: "start" });
  }, []);

  useEffect(() => {
    const timer = setInterval(() => {
      const remaining = new Date(payment.heldUntil).getTime() - Date.now();
      setLeft(remaining);
      if (remaining <= 0) {
        clearInterval(timer);
        api("/api/appointments/release", { token, method: "POST", body: { slotId: payment.slotId } })
          .catch(() => {})
          .finally(() => leaveRef.current("Minęło 10 minut. Termin wrócił do grafiku."));
      }
    }, 250);
    return () => clearInterval(timer);
  }, [payment.heldUntil, payment.slotId, token]);

  async function pay(event) {
    event.preventDefault();
    if (!card.trim() || !expiry.trim() || !cvc.trim()) {
      setError("Uzupełnij dane karty. To płatność demonstracyjna.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      await api("/api/appointments", { token, method: "POST", body: { slotId: payment.slotId } });
      onPaid();
    } catch (reason) {
      setBusy(false);
      setError(reason.message);
    }
  }

  async function cancel() {
    setBusy(true);
    try {
      await api("/api/appointments/release", { token, method: "POST", body: { slotId: payment.slotId } });
    } catch {
      // Po 10 minutach termin i tak wraca do grafiku.
    }
    onLeave("");
  }

  return (
    <section className="panel stack" id="platnosc">
      <h2>Płatność</h2>
      <p className="lede">{payment.doctorName}</p>
      <p>{when(payment.startsAt)}</p>
      <p className="countdown" aria-live="polite">{formatLeft(left)}</p>
      <p className="hint">Termin jest przytrzymany przez 10 minut. Bez płatności wraca do grafiku.</p>
      <p className="hint">Płatność demonstracyjna. Żadna karta nie zostanie obciążona. Kwota: {zloty(payment.visitPrice)}.</p>
      <form className="stack" onSubmit={pay}>
        <label>Numer karty<input value={card} onChange={(event) => setCard(event.target.value)} placeholder="4242 4242 4242 4242" /></label>
        <div className="row">
          <label>Ważność<input value={expiry} onChange={(event) => setExpiry(event.target.value)} placeholder="12/28" /></label>
          <label>CVC<input value={cvc} onChange={(event) => setCvc(event.target.value)} placeholder="123" /></label>
        </div>
        {error && <p className="error">{error}</p>}
        <div className="row">
          <button className="primary" type="submit" disabled={busy || left <= 0}>Zapłać {zloty(payment.visitPrice)}</button>
          <button className="secondary" type="button" onClick={cancel} disabled={busy}>Anuluj płatność</button>
        </div>
      </form>
    </section>
  );
}

function opinie(count) {
  if (count === 1) return "opinia";
  const mod10 = count % 10;
  const mod100 = count % 100;
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return "opinie";
  return "opinii";
}

function RatingLine({ rating, count }) {
  if (!count) return <span className="meta">Brak opinii</span>;
  const rounded = Math.round(rating);
  return (
    <span className="meta rating">
      <span className="stars" aria-hidden="true">{"★".repeat(rounded)}{"☆".repeat(5 - rounded)}</span>
      {Number(rating).toFixed(1).replace(".", ",")} · {count} {opinie(count)}
    </span>
  );
}

function HeartButton({ saved, onClick, inline }) {
  return (
    <button
      type="button"
      className={`heart${inline ? " inline" : ""}${saved ? " on" : ""}`}
      aria-pressed={saved}
      aria-label={saved ? "Usuń z zapisanych" : "Zapisz specjalistę"}
      onClick={onClick}
    >
      {saved ? "♥" : "♡"}
    </button>
  );
}

function DoctorCard({ doctor, onOpen, onSave }) {
  return (
    <article className="doctor-card">
      <button type="button" className="card-open" onClick={() => onOpen(doctor.id)}>
        <Avatar name={doctor.fullName} photo={doctor.avatarData} />
        <span>
          <strong>{doctor.title} {doctor.fullName}</strong>
          <span className="spec">{doctor.specialization}</span>
          <span className="meta">{doctor.city} · {doctor.hoursLabel} · {zloty(doctor.visitPrice)}</span>
          <RatingLine rating={doctor.rating} count={doctor.reviewCount} />
          <span className="meta">{doctor.nextFreeAt ? `Najbliższy wolny: ${when(doctor.nextFreeAt)}` : "Brak wolnego terminu"}</span>
        </span>
      </button>
      <HeartButton saved={doctor.saved} onClick={() => onSave(doctor)} />
    </article>
  );
}

function ReviewPanel({ doctorId, token, onChanged }) {
  const [rows, setRows] = useState([]);
  const [stars, setStars] = useState(5);
  const [text, setText] = useState("");
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");

  async function load() {
    const data = await api(`/api/doctors/${doctorId}/reviews`, { token });
    setRows(data);
    const mine = data.find((row) => row.mine);
    if (mine) {
      setStars(mine.stars);
      setText(mine.text);
    }
  }

  useEffect(() => {
    load().catch((reason) => setError(reason.message));
  }, [doctorId]);

  async function submit(event) {
    event.preventDefault();
    setError("");
    setMessage("");
    try {
      await api(`/api/doctors/${doctorId}/reviews`, { token, method: "POST", body: { stars, text } });
      setMessage("Opinia zapisana.");
      await load();
      onChanged?.();
    } catch (reason) {
      setError(reason.message);
    }
  }

  return (
    <div className="stack">
      <h3>Opinie</h3>
      {rows.filter((row) => !row.mine).length === 0 && !rows.some((row) => row.mine) && <p className="hint">Ten lekarz nie ma jeszcze opinii.</p>}
      {rows.filter((row) => !row.mine).map((row) => (
        <article className="record" key={row.id}>
          <strong>{row.patientName}</strong>
          <span className="stars">{"★".repeat(row.stars)}{"☆".repeat(5 - row.stars)}</span>
          <div>{row.text}</div>
        </article>
      ))}
      <form className="stack" onSubmit={submit}>
        <p className="hint">{rows.some((row) => row.mine) ? "Twoja opinia" : "Twoja ocena"}</p>
        <div className="star-pick">
          {[1, 2, 3, 4, 5].map((value) => (
            <button type="button" key={value} className={value <= stars ? "star on" : "star"} onClick={() => setStars(value)} aria-label={`${value} ${value === 1 ? "gwiazdka" : "gwiazdek"}`}>★</button>
          ))}
        </div>
        <label>Opinia
          <textarea value={text} onChange={(event) => setText(event.target.value)} placeholder="Jak minęła wizyta?" />
        </label>
        {message && <p className="ok">{message}</p>}
        {error && <p className="error">{error}</p>}
        <button className="primary" type="submit">Zapisz opinię</button>
      </form>
    </div>
  );
}

function PatientDesk({ session, onSession, page, onPage }) {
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
  const [confirm, setConfirm] = useState(null);
  const [payment, setPayment] = useState(null);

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

  useEffect(() => {
    if (page === "search") {
      setSelectedId("");
      setPayment(null);
      setConfirm(null);
      setSlots([]);
    }
  }, [page]);

  async function openDoctor(id) {
    setSelectedId(id);
    setError("");
    setMessage("");
    onPage("doctor");
    setSlots(await api(`/api/doctors/${id}/slots`, { token: session.token }));
  }

  async function toggleSave(doctor) {
    setError("");
    try {
      const result = await api(`/api/doctors/${doctor.id}/save`, { token: session.token, method: "POST" });
      setDoctors((rows) => rows.map((item) => item.id === doctor.id ? { ...item, saved: result.saved } : item));
    } catch (reason) {
      setError(reason.message);
    }
  }

  async function startHold() {
    const slot = confirm;
    setConfirm(null);
    setError("");
    setMessage("");
    try {
      const hold = await api("/api/appointments/hold", { token: session.token, method: "POST", body: { slotId: slot.slotId } });
      setPayment({
        slotId: slot.slotId,
        startsAt: hold.startsAt,
        heldUntil: hold.heldUntil,
        visitPrice: hold.visitPrice,
        doctorName: selected ? `${selected.title} ${selected.fullName}` : "Wizyta"
      });
      onPage("payment");
      await reload(selectedId);
    } catch (reason) {
      setError(reason.message);
    }
  }

  async function book(slotId) {
    setError("");
    setMessage("");
    try {
      await api("/api/appointments", { token: session.token, method: "POST", body: { slotId } });
      setMessage("Wizyta zapisana. Powiadomienie dojdzie osobno, z kolejki.");
      await reload(selectedId);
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
      {page === "payment" && payment && (
        <PaymentScreen
          payment={payment}
          token={session.token}
          onPaid={async () => {
            setPayment(null);
            setMessage("Wizyta zapisana. Powiadomienie dojdzie osobno, z kolejki.");
            onPage("search");
            await reload("");
          }}
          onLeave={(text) => {
            setPayment(null);
            if (text) setMessage(text);
            onPage("doctor");
            reload(selectedId);
          }}
        />
      )}
      {page === "search" && <section className="panel stack" id="umow">
        {(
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
                <DoctorCard key={doctor.id} doctor={doctor} onOpen={openDoctor} onSave={toggleSave} />
              ))}
            </div>
            {visible.length === 0 && <p>Nie ma lekarza dla tych kryteriów.</p>}
          </div>
        )}
        {message && <p className="ok">{message}</p>}
        {error && <p className="error">{error}</p>}
      </section>}
      {page === "doctor" && selected && (
        <section className="panel stack">
          <div className="stack">
            <button type="button" className="secondary back" onClick={() => onPage("search")}>Wróć do listy</button>
            <div className="profile-head">
              <Avatar name={selected.fullName} photo={selected.avatarData} large />
              <div className="profile-copy">
                <p className="kicker">{selected.specialization}</p>
                <div className="name-row">
                  <h2>{selected.title} {selected.fullName}</h2>
                  <HeartButton saved={selected.saved} inline onClick={() => toggleSave(selected)} />
                </div>
                <RatingLine rating={selected.rating} count={selected.reviewCount} />
                <p className="lede">{selected.clinicName}, {selected.street}, {selected.city}</p>
              </div>
            </div>
            <p>{selected.bio}</p>
            <div className="facts">
              <div className="fact"><span>Godziny</span>{selected.hoursLabel}</div>
              <div className="fact"><span>Wizyta</span>{zloty(selected.visitPrice)} · 30 min</div>
              <div className="fact"><span>Najbliższy wolny</span>{selected.nextFreeAt ? when(selected.nextFreeAt) : "brak"}</div>
            </div>
            {message && <p className="ok">{message}</p>}
            {error && <p className="error">{error}</p>}
            <ScheduleView
              slots={slots}
              renderSlot={(slot) => slot.isClosed ? (
                <button type="button" className="time-btn closed" key={slot.slotId} disabled>
                  {timeOnly(slot.startsAt)}
                  <small>Zamknięte · {zloty(slot.visitPrice)}{slot.note ? ` · ${slot.note}` : ""}</small>
                </button>
              ) : slot.isBooked ? (
                <button type="button" className="time-btn busy" key={slot.slotId} onClick={() => book(slot.slotId)}>
                  {timeOnly(slot.startsAt)}
                  <span>Zajęty — pokaż odmowę</span>
                </button>
              ) : slot.isHeld && slot.heldByMe ? (
                <button type="button" className="time-btn hold" key={slot.slotId} onClick={() => {
                  setPayment({
                    slotId: slot.slotId,
                    startsAt: slot.startsAt,
                    heldUntil: slot.heldUntil,
                    visitPrice: slot.visitPrice,
                    doctorName: `${selected.title} ${selected.fullName}`
                  });
                  onPage("payment");
                }}>
                  {timeOnly(slot.startsAt)}
                  <small>Dokończ płatność · {zloty(slot.visitPrice)} · <Remaining until={slot.heldUntil} /></small>
                </button>
              ) : slot.isHeld ? (
                <button type="button" className="time-btn hold" key={slot.slotId} onClick={() => setError("Termin jest w trakcie płatności innego pacjenta.")}>
                  {timeOnly(slot.startsAt)}
                  <small>W trakcie płatności · {zloty(slot.visitPrice)} · <Remaining until={slot.heldUntil} onDone={() => reload(selectedId)} /></small>
                </button>
              ) : (
                <button type="button" className="time-btn free" key={slot.slotId} onClick={() => { setError(""); setConfirm(slot); }}>
                  {timeOnly(slot.startsAt)}
                  <small>Rezerwuj · {zloty(slot.visitPrice)}</small>
                </button>
              )}
            />
            <ReviewPanel doctorId={selected.id} token={session.token} onChanged={() => reload(selected.id)} />
          </div>
        </section>
      )}
      {confirm && (
        <div className="modal-back" role="dialog" aria-modal="true">
          <div className="modal">
            <h2>Potwierdzenie</h2>
            <p>Czy na pewno chcesz zarezerwować ten dzień i tę godzinę?</p>
            <strong>{when(confirm.startsAt)}</strong>
            <div className="row">
              <button type="button" className="primary" onClick={startHold}>Tak</button>
              <button type="button" className="secondary" onClick={() => setConfirm(null)}>Nie</button>
            </div>
          </div>
        </div>
      )}

      {page === "search" && <section className="panel stack" id="moje-wizyty">
        <h2>Moje wizyty</h2>
        {upcoming.length === 0 && earlier.length === 0 && <p>Brak wizyt.</p>}
        {upcoming.map((visit) => (
          <VisitCard key={visit.id} visit={visit} onCancel={cancel} />
        ))}
        {earlier.length > 0 && <h3>Wcześniejsze</h3>}
        {earlier.map((visit) => (
          <VisitCard key={visit.id} visit={visit} />
        ))}
      </section>}

      {page === "profile" && <section className="panel stack" id="profil">
        <h2>Mój profil</h2>
        <p className="lede">Tu zmienisz zdjęcie i dane konta. Zapis dotyczy tylko zalogowanego pacjenta.</p>
        <ProfileEditor
          token={session.token}
          role="Patient"
          onSaved={(form) => onSession({ ...session, fullName: form.fullName, avatarData: form.avatarData || null })}
        />
      </section>}

      {page === "saved" && (
        <section className="panel stack">
          <h2>Zapisani specjaliści</h2>
          <p className="lede">Serce na karcie lekarza zapisuje go tutaj.</p>
          <div className="cards">
            {doctors.filter((doctor) => doctor.saved).map((doctor) => (
              <DoctorCard key={doctor.id} doctor={doctor} onOpen={openDoctor} onSave={toggleSave} />
            ))}
          </div>
          {doctors.every((doctor) => !doctor.saved) && <p>Nie masz zapisanych specjalistów.</p>}
        </section>
      )}

      {page === "records" && <section className="panel stack" id="kartoteka">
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
      </section>}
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

function DoctorDesk({ session, onSession }) {
  const [visits, setVisits] = useState([]);
  const [slots, setSlots] = useState([]);
  const [profile, setProfile] = useState(null);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");
  const [editing, setEditing] = useState(null);
  const [note, setNote] = useState("");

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

  function openSlot(slot) {
    setEditing(slot);
    setNote(slot.note || "");
    setError("");
  }

  async function saveSlot(closed) {
    if (!editing || !session.doctorId) return;
    setError("");
    try {
      await api(`/api/doctors/${session.doctorId}/slots/${editing.slotId}`, {
        token: session.token,
        method: "PUT",
        body: { closed, note }
      });
      setMessage(closed ? "Godzina zamknięta." : "Godzina zapisana.");
      setEditing(null);
      await reload();
    } catch (reason) {
      setError(reason.message);
    }
  }

  const visitById = new Map(visits.map((visit) => [visit.id, visit]));
  const scheduled = visits.filter((visit) => visit.status === "Scheduled");
  const earlier = visits.filter((visit) => visit.status !== "Scheduled");

  return (
    <>
      <section className="panel stack">
        <h2>Profil lekarza</h2>
        <p className="lede">Zdjęcie, opis i godziny przyjęć. Grafik układa wolne terminy na rok do przodu.</p>
        <ProfileEditor
          token={session.token}
          role="Doctor"
          onSaved={(form) => {
            onSession({ ...session, fullName: form.fullName, avatarData: form.avatarData || null });
            reload();
          }}
          onHoursSaved={reload}
        />
      </section>
      <section className="panel stack">
        <h2>Kalendarz wizyt</h2>
        <p className="lede">
          {profile ? `${profile.title} ${profile.fullName}, ${profile.specialization}, ${profile.hoursLabel}. ` : ""}
          Najpierw widać tydzień, potem miesiąc, a dalej kalendarz na rok. Kliknij godzinę, żeby ją zamknąć, otworzyć albo dopisać notatkę. Wizyta i płatność zostają. Widzisz wyłącznie własne wizyty.
        </p>
        {message && <p className="ok">{message}</p>}
        {error && <p className="error">{error}</p>}
        <ScheduleView
          slots={slots}
          renderSlot={(slot) => {
            const visit = slot.appointmentId ? visitById.get(slot.appointmentId) : null;
            const label = visit
              ? visit.patientName
              : slot.isClosed
                ? `zamknięta${slot.note ? ` · ${slot.note}` : ""}`
                : slot.isHeld
                  ? "płatność"
                  : `wolna · ${zloty(slot.visitPrice)}`;
            return (
              <button type="button" className={`time-btn ${slot.isClosed || slot.isHeld ? "hold" : "free"}`} key={slot.slotId} onClick={() => openSlot(slot)}>
                {timeOnly(slot.startsAt)}
                <small>{label}</small>
              </button>
            );
          }}
        />
        {editing && (
          <div className="modal-back" role="dialog" aria-modal="true">
            <div className="modal">
              <h2>{when(editing.startsAt)}</h2>
              <p>{editing.isBooked ? "Ta godzina ma wizytę." : editing.isHeld ? "Ta godzina jest w trakcie płatności." : editing.isClosed ? "Godzina jest zamknięta." : "Godzina jest wolna."}</p>
              {(editing.isBooked || editing.isHeld) && <p className="hint">Nie da się jej zamknąć ani usunąć, dopóki wizyta albo płatność trwa.</p>}
              <label>Notatka
                <input maxLength={200} value={note} onChange={(event) => setNote(event.target.value)} placeholder="Na przykład: szkolenie, przerwa" />
              </label>
              <div className="row">
                {!editing.isBooked && !editing.isHeld && (
                  <button type="button" className={editing.isClosed ? "primary" : "danger"} onClick={() => saveSlot(!editing.isClosed)}>
                    {editing.isClosed ? "Otwórz tę godzinę" : "Zamknij tę godzinę"}
                  </button>
                )}
                <button type="button" className="secondary" onClick={() => saveSlot(editing.isClosed)}>Zapisz notatkę</button>
                <button type="button" className="secondary" onClick={() => setEditing(null)}>Anuluj</button>
              </div>
            </div>
          </div>
        )}
        <h3>Wizyty do obsłużenia</h3>
        {scheduled.map((visit) => <VisitEditor key={visit.id} visit={visit} onComplete={complete} onAct={act} />)}
        {scheduled.length === 0 && <p>Brak umówionych wizyt. Wolne terminy są w grafiku powyżej.</p>}
        {earlier.length > 0 && <h3>Wcześniejsze</h3>}
        {earlier.map((visit) => <VisitEditor key={visit.id} visit={visit} onComplete={complete} onAct={act} />)}
      </section>
    </>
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
