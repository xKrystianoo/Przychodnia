import { useEffect, useState } from "react";
import { api } from "./api";

const STATUS = {
  Scheduled: "Zaplanowana",
  Completed: "Zakończona",
  Cancelled: "Anulowana",
  NoShow: "Nieobecność"
};

const ACCOUNTS = [
  ["jan@demo.pl", "Pacjent"],
  ["ewa@demo.pl", "Pacjentka z już umówioną wizytą"],
  ["anna@demo.pl", "Lekarz, kardiologia"],
  ["piotr@demo.pl", "Lekarz, medycyna rodzinna"],
  ["recepcja@demo.pl", "Recepcja"]
];

function when(iso) {
  return new Date(iso).toLocaleString("pl-PL", {
    timeZone: "Europe/Warsaw",
    weekday: "short",
    day: "2-digit",
    month: "2-digit",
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

  if (!session) {
    return <Login onSuccess={login} />;
  }

  return (
    <>
      <header className="app-header">
        <div>
          <strong>{session.fullName}</strong>
          <p>{session.role === "Patient" ? "Pacjent" : session.role === "Doctor" ? "Lekarz" : "Recepcja"}</p>
        </div>
        <button className="secondary" onClick={logout}>Wyloguj</button>
      </header>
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
      const data = await api("/api/auth/login", { method: "POST", body: { email, password } });
      onSuccess(data);
    } catch (reason) {
      setError(reason.message);
    }
  }

  return (
    <form className="panel login stack" onSubmit={submit}>
      <h1>Rezerwacja wizyt</h1>
      <p>Hasło każdego konta: <code>demo123</code></p>
      <label>
        E-mail
        <input value={email} onChange={(event) => setEmail(event.target.value)} />
      </label>
      <label>
        Hasło
        <input type="password" value={password} onChange={(event) => setPassword(event.target.value)} />
      </label>
      {error && <p className="error">{error}</p>}
      <button type="submit">Zaloguj</button>
      <div className="accounts">
        {ACCOUNTS.map(([account, role]) => (
          <div key={account}><code>{account}</code> — {role}</div>
        ))}
      </div>
    </form>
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
    <aside className="panel">
      <h2>Powiadomienia z kolejki</h2>
      <p className="accounts">Wpis pojawia się po tym, jak RabbitMQ odbierze zdarzenie. Ekran rezerwacji na to nie czeka.</p>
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
  const [doctorId, setDoctorId] = useState("");
  const [slots, setSlots] = useState([]);
  const [visits, setVisits] = useState([]);
  const [history, setHistory] = useState([]);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");

  async function reload(selected = doctorId) {
    const [doctorRows, visitRows, recordRows] = await Promise.all([
      api("/api/doctors", { token: session.token }),
      api("/api/appointments", { token: session.token }),
      api("/api/records/mine", { token: session.token })
    ]);
    setDoctors(doctorRows);
    setVisits(visitRows);
    setHistory(recordRows);
    const current = selected || doctorRows[0]?.id || "";
    setDoctorId(current);
    if (current) {
      setSlots(await api(`/api/doctors/${current}/slots`, { token: session.token }));
    }
  }

  useEffect(() => {
    reload().catch((reason) => setError(reason.message));
  }, []);

  async function chooseDoctor(id) {
    setDoctorId(id);
    setError("");
    setSlots(await api(`/api/doctors/${id}/slots`, { token: session.token }));
  }

  async function book(slotId) {
    setError("");
    setMessage("");
    try {
      await api("/api/appointments", { token: session.token, method: "POST", body: { slotId } });
      setMessage("Wizyta zapisana. Powiadomienie dojdzie osobno, z kolejki.");
      await reload(doctorId);
    } catch (reason) {
      setError(reason.message);
    }
  }

  async function cancel(id) {
    setError("");
    await api(`/api/appointments/${id}/cancel`, { token: session.token, method: "POST" });
    setMessage("Wizyta anulowana, termin wrócił do grafiku.");
    await reload(doctorId);
  }

  const groups = new Map();
  for (const slot of slots) {
    const label = dayLabel(slot.startsAt);
    if (!groups.has(label)) groups.set(label, []);
    groups.get(label).push(slot);
  }

  return (
    <>
      <section className="panel stack">
        <h2>Umów wizytę</h2>
        <div className="doctor-pick">
          {doctors.map((doctor) => (
            <button
              type="button"
              key={doctor.id}
              className={doctor.id === doctorId ? "choice active" : "choice"}
              onClick={() => chooseDoctor(doctor.id)}
            >
              <strong>{doctor.fullName}</strong>
              <div>{doctor.specialization}</div>
              <div>{doctor.hoursLabel}</div>
            </button>
          ))}
        </div>
        {message && <p className="ok">{message}</p>}
        {error && <p className="error">{error}</p>}
        {[...groups.entries()].map(([day, daySlots]) => (
          <div key={day}>
            <h3>{day}</h3>
            {daySlots.map((slot) => (
              <div className="slot row" key={slot.slotId}>
                <span>{when(slot.startsAt)}–{new Date(slot.endsAt).toLocaleTimeString("pl-PL", { timeZone: "Europe/Warsaw", hour: "2-digit", minute: "2-digit" })}</span>
                {slot.isBooked
                  ? <button className="secondary" onClick={() => book(slot.slotId)}>Zajęty — pokaż odmowę</button>
                  : <button onClick={() => book(slot.slotId)}>Rezerwuj</button>}
              </div>
            ))}
          </div>
        ))}
      </section>
      <section className="panel stack">
        <h2>Moje wizyty</h2>
        {visits.length === 0 && <p>Brak wizyt.</p>}
        {visits.map((visit) => (
          <article className="visit" key={visit.id}>
            <div className="row">
              <strong>{when(visit.startsAt)}</strong>
              <span className="badge">{STATUS[visit.status] || visit.status}</span>
            </div>
            <div>{visit.doctorName}, {visit.specialization}</div>
            {visit.status === "Scheduled" && <button className="danger" onClick={() => cancel(visit.id)}>Anuluj</button>}
          </article>
        ))}
      </section>
      <section className="panel stack">
        <h2>Kartoteka</h2>
        {history.length === 0 && <p>Po zakończonej wizycie pojawią się tu diagnoza i zalecenia.</p>}
        {history.map((record) => (
          <article className="visit" key={record.appointmentId}>
            <strong>{when(record.startsAt)} — {record.doctorName}</strong>
            <div>Diagnoza: {record.diagnosis}</div>
            <div>Zalecenia: {record.recommendations}</div>
          </article>
        ))}
      </section>
    </>
  );
}

function DoctorDesk({ session }) {
  const [visits, setVisits] = useState([]);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");

  async function reload() {
    setVisits(await api("/api/appointments", { token: session.token }));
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
    setMessage(action === "cancel" ? "Wizyta anulowana." : "Oznaczono nieobecność.");
    await reload();
  }

  return (
    <section className="panel stack">
      <h2>Kalendarz wizyt</h2>
      {message && <p className="ok">{message}</p>}
      {error && <p className="error">{error}</p>}
      {visits.length === 0 && <p>Brak wizyt w grafiku.</p>}
      {visits.map((visit) => (
        <VisitEditor key={visit.id} visit={visit} onComplete={complete} onAct={act} />
      ))}
    </section>
  );
}

function VisitEditor({ visit, onComplete, onAct }) {
  const [diagnosis, setDiagnosis] = useState("");
  const [recommendations, setRecommendations] = useState("");

  return (
    <article className="visit stack">
      <div className="row">
        <strong>{when(visit.startsAt)}</strong>
        <span className="badge">{STATUS[visit.status] || visit.status}</span>
      </div>
      <div>{visit.patientName}</div>
      {visit.status === "Completed" && (
        <div>Diagnoza: {visit.diagnosis}. Zalecenia: {visit.recommendations}</div>
      )}
      {visit.status === "Scheduled" && (
        <>
          <input placeholder="Diagnoza" value={diagnosis} onChange={(event) => setDiagnosis(event.target.value)} />
          <textarea placeholder="Zalecenia" value={recommendations} onChange={(event) => setRecommendations(event.target.value)} />
          <div className="row">
            <button onClick={() => onComplete(visit.id, diagnosis, recommendations)}>Zakończ i zapisz kartotekę</button>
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
  const [error, setError] = useState("");

  async function reload() {
    setVisits(await api("/api/appointments", { token: session.token }));
  }

  useEffect(() => {
    reload().catch((reason) => setError(reason.message));
  }, []);

  async function act(id, action) {
    setError("");
    try {
      await api(`/api/appointments/${id}/${action}`, { token: session.token, method: "POST" });
      await reload();
    } catch (reason) {
      setError(reason.message);
    }
  }

  return (
    <section className="panel stack">
      <h2>Wizyty przychodni</h2>
      <p className="accounts">Recepcja anuluje termin albo oznacza nieobecność. Diagnozę zapisuje lekarz.</p>
      {error && <p className="error">{error}</p>}
      {visits.map((visit) => (
        <article className="visit" key={visit.id}>
          <div className="row">
            <strong>{when(visit.startsAt)}</strong>
            <span className="badge">{STATUS[visit.status] || visit.status}</span>
          </div>
          <div>{visit.patientName} u {visit.doctorName}</div>
          {visit.diagnosis && <div>Diagnoza: {visit.diagnosis}</div>}
          {visit.status === "Scheduled" && (
            <div className="row">
              <button className="secondary" onClick={() => act(visit.id, "no-show")}>Nieobecność</button>
              <button className="danger" onClick={() => act(visit.id, "cancel")}>Anuluj</button>
            </div>
          )}
        </article>
      ))}
    </section>
  );
}
