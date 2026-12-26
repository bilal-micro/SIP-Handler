import React, { useEffect, useRef, useState } from "react";

type NodeId = "input" | "vm" | "reg" | "sip" | "call" | "xfer" | "export";
type NodeStatus = "idle" | "processing" | "success" | "error";
type ScenarioKey = "standard" | "burst" | "failure";

interface SimNode {
  id: NodeId;
  x: number;
  y: number;
  w: number;
  h: number;
  title: string;
  sub: string;
}

interface SimEdge {
  id: string;
  path: string;
}

interface SimStep {
  edge: string;
  node: NodeId;
  state: NodeStatus;
  target: NodeId;
  tState: NodeStatus;
  tag: string;
  msg: string;
  payload: string;
  kind?: "error";
  sipInc?: number;
  errInc?: number;
  multi?: number;
}

interface LogEntry {
  id: number;
  tag: string;
  time: string;
  msg: string;
  payload: string;
  tone: "info" | "success" | "error";
}

const NODES: SimNode[] = [
  { id: "input",  x: 24,  y: 50,  w: 165, h: 74, title: "AccountTextFile",    sub: "account.txt / picker" },
  { id: "vm",     x: 235, y: 50,  w: 175, h: 74, title: "MVVM ViewModel",     sub: "SIP / Call / Transfer VM" },
  { id: "reg",    x: 458, y: 50,  w: 185, h: 74, title: "RegistManyAccounts", sub: "Task.Run worker pool" },
  { id: "sip",    x: 682, y: 155, w: 156, h: 90, title: "SIP Server",         sub: "OzekiSDK TCP / UDP" },
  { id: "call",   x: 458, y: 265, w: 185, h: 74, title: "CallManyNumbers",    sub: "registEvent listener" },
  { id: "xfer",   x: 235, y: 265, w: 175, h: 74, title: "TransferCalls",      sub: "Attend / Blind REFER" },
  { id: "export", x: 24,  y: 265, w: 165, h: 74, title: "Export.cs",          sub: "lock(OBJ/OBJ1) logs" },
];

const EDGES: SimEdge[] = [
  { id: "input-vm",    path: "M 189 87 L 235 87" },
  { id: "vm-reg",      path: "M 410 87 L 458 87" },
  { id: "reg-sip",     path: "M 643 87 Q 760 87 760 155" },
  { id: "sip-reg",     path: "M 730 155 Q 700 112 643 108" },
  { id: "reg-call",    path: "M 550 124 L 550 265" },
  { id: "call-sip",    path: "M 643 302 Q 760 302 760 245" },
  { id: "sip-call",    path: "M 730 245 Q 700 285 643 285" },
  { id: "call-xfer",   path: "M 458 302 L 410 302" },
  { id: "xfer-sip",    path: "M 322 265 Q 520 198 682 198" },
  { id: "xfer-export", path: "M 235 302 L 189 302" },
  { id: "reg-export",  path: "M 480 124 Q 260 185 110 265" },
  { id: "call-export", path: "M 458 326 Q 300 385 110 339" },
  { id: "call-reg",    path: "M 518 265 L 518 124" },
];

const SCENARIOS: Record<ScenarioKey, { label: string; title: string; threads: number; steps: SimStep[] }> = {
  standard: {
    label: "Run Standard Flow",
    title: "Standard Registration & Outbound Call",
    threads: 2,
    steps: [
      { edge: "input-vm", node: "input", state: "success", target: "vm", tState: "processing", tag: "PARSE", msg: "AccountTextFile.Handel() loaded pipe-delimited accounts", payload: "sip.example.com|Line1|1001|1001|REDACTED|203.0.113.10:5060" },
      { edge: "vm-reg", node: "vm", state: "success", target: "reg", tState: "processing", tag: "CMD", msg: "startBTN.Execute() configured RegistManyAccounts (UDP, ThreadNumber=2)", payload: "Operation=true | isTransfer=false | RegistTimer=1000ms" },
      { edge: "reg-sip", node: "reg", state: "processing", target: "sip", tState: "processing", tag: "SIP", msg: "SoftPhone.RegisterPhoneLine() -> REGISTER sip:sip.example.com", payload: "CreateSoftPhone(5000, 10000, UserAgent)" },
      { edge: "sip-reg", node: "sip", state: "success", target: "reg", tState: "success", tag: "200 OK", sipInc: 1, msg: "RegistrationStateChanged -> StatusCode=200 OK", payload: "registEvent(Tuple<IPhoneLine, ISoftPhone>)" },
      { edge: "reg-export", node: "reg", state: "success", target: "export", tState: "processing", tag: "LOG", msg: "Export.ExportAccount() lock(OBJ) -> ./list_sip/account_200.txt", payload: "sip.example.com|Line1|1001|1001|REDACTED|203.0.113.10:5060" },
      { edge: "reg-call", node: "reg", state: "success", target: "call", tState: "processing", tag: "EVENT", msg: "CallManyNumbers.RegistrationAccount() cloned Numbers list", payload: "ThreadNumber=2 | RingTimer=1000ms" },
      { edge: "call-sip", node: "call", state: "processing", target: "sip", tState: "processing", tag: "INVITE", msg: "call.Start() -> INVITE +15550100100@sip.example.com", payload: "CallID=ozeki-call-01a9" },
      { edge: "sip-call", node: "sip", state: "success", target: "call", tState: "success", tag: "InCall", sipInc: 1, msg: "CallStateChanged -> 200 CallState.InCall (FinishCallTimer)", payload: "HangUp() scheduled after timer expiry" },
      { edge: "call-export", node: "call", state: "success", target: "export", tState: "success", tag: "EXPORT", msg: "Export.ExportCall() lock(OBJ1) -> ./list_call/call_+15550100100_200.txt", payload: "...|200|+15550100100|200:InCall" },
    ],
  },
  burst: {
    label: "High Concurrency / Attended Transfer",
    title: "High Concurrency Burst & Attended Transfer",
    threads: 4,
    steps: [
      { edge: "input-vm", node: "input", state: "success", target: "vm", tState: "processing", tag: "BATCH", msg: "Loaded transfer queue into TransferCallsViewModel", payload: "Mode=Attend | RepeatMode=ByTimer | Numbers=2" },
      { edge: "vm-reg", node: "vm", state: "success", target: "reg", tState: "processing", tag: "POOL", msg: "Burst start: 4 Task.Run workers staggered (100ms)", payload: "Operation=true | isTransfer=true | TCP" },
      { edge: "reg-sip", node: "reg", state: "processing", target: "sip", tState: "processing", tag: "BURST", msg: "Parallel REGISTER dispatched for trunks 1001–1004", payload: "isTaken=true claimed across worker loop", multi: 3 },
      { edge: "sip-reg", node: "sip", state: "success", target: "reg", tState: "success", tag: "200 OK", sipInc: 4, msg: "4/4 phone lines registered simultaneously", payload: "StatusCode=200 -> registEvent x4", multi: 3 },
      { edge: "reg-call", node: "reg", state: "success", target: "call", tState: "processing", tag: "FANOUT", msg: "CallManyNumbers spawned concurrent calls (50ms stagger)", payload: "Targets: +15550100111, +15550100222", multi: 2 },
      { edge: "call-sip", node: "call", state: "processing", target: "sip", tState: "processing", tag: "INVITE", msg: "Dual outbound legs established toward SIP proxy", payload: "Leg A: call-881 | Leg B: call-882", multi: 2 },
      { edge: "sip-call", node: "sip", state: "success", target: "call", tState: "success", tag: "200 OK", sipInc: 2, msg: "Both legs reached CallState.InCall -> callStartEvent", payload: "AcceptedCall.Count == 2" },
      { edge: "call-xfer", node: "call", state: "success", target: "xfer", tState: "processing", tag: "EVENT", msg: "TransferCalls.CallAccepted() triggered AttendTransfer()", payload: "AcceptedCall[0].AttendedTransfer(AcceptedCall[1])" },
      { edge: "xfer-sip", node: "xfer", state: "processing", target: "sip", tState: "success", tag: "REFER", msg: "SIP REFER bridged Leg A <-> Leg B on proxy", payload: "202 Accepted (Transfer Completed)" },
      { edge: "xfer-export", node: "xfer", state: "success", target: "export", tState: "success", tag: "EXPORT", msg: "Export.ExportAttend() -> ./transfer_calls/+15550100111_+15550100222_Attend.txt", payload: "...|+15550100111:+15550100222:Attend" },
    ],
  },
  failure: {
    label: "Failure & Recovery Path",
    title: "SIP Error Code, Drop & RefreshAccount Recovery",
    threads: 2,
    steps: [
      { edge: "input-vm", node: "input", state: "success", target: "vm", tState: "processing", tag: "INPUT", msg: "Loaded accounts with errorCode=403 & codeStop1=486", payload: "errorHandler='Stop Without Accounts Errors'" },
      { edge: "vm-reg", node: "vm", state: "success", target: "reg", tState: "processing", tag: "START", msg: "RegistManyAccounts.Regist() launched worker pool", payload: "TransportType=UDP | ThreadNumber=2" },
      { edge: "reg-sip", node: "reg", state: "processing", target: "sip", tState: "processing", tag: "REGISTER", msg: "Attempt REGISTER for line 1002 -> 203.0.113.10:5060", payload: "RegisterName=1002 | UserName=1002" },
      { edge: "sip-reg", node: "sip", state: "error", target: "reg", tState: "error", kind: "error", errInc: 1, tag: "403 ERR", msg: "SIP 403 Forbidden matched configured errorCode", payload: "StartStopState=false | MessageBox alert" },
      { edge: "reg-export", node: "reg", state: "error", target: "export", tState: "processing", kind: "error", tag: "LOG ERR", msg: "Export.ExportAccount() -> ./list_call/account_403.txt", payload: "sip.example.com|Line2|1002|1002|REDACTED|203.0.113.10:5060" },
      { edge: "call-sip", node: "call", state: "processing", target: "sip", tState: "error", kind: "error", tag: "486 BUSY", msg: "Active call returned codeStop1 (486 Busy Here)", payload: "call.HangUp() & counter++" },
      { edge: "call-reg", node: "call", state: "error", target: "reg", tState: "processing", kind: "error", errInc: 1, tag: "RECOVER", msg: "Exception caught -> RegistManyAccounts.RefreshAccount()", payload: "Re-registering line & writing *_refresh.txt" },
      { edge: "reg-sip", node: "reg", state: "processing", target: "sip", tState: "processing", tag: "RETRY", msg: "Re-sent REGISTER after connection interruption", payload: "SoftPhone.RegisterPhoneLine(phoneLine)" },
      { edge: "sip-reg", node: "sip", state: "success", target: "reg", tState: "success", tag: "200 OK", sipInc: 1, msg: "Recovery succeeded -> ./list_call/account_200_refresh.txt", payload: "StatusCode=200 OK (Line Restored)" },
      { edge: "reg-export", node: "reg", state: "success", target: "export", tState: "success", tag: "LOG OK", msg: "Exported recovery record & resumed idle state", payload: "Thread-safe lock(OBJ) write complete" },
    ],
  },
};

const INITIAL_NODE_STATES: Record<NodeId, NodeStatus> = {
  input: "idle",
  vm: "idle",
  reg: "idle",
  sip: "idle",
  call: "idle",
  xfer: "idle",
  export: "idle",
};

const STATUS_STROKE: Record<NodeStatus, string> = {
  idle: "#475569",
  processing: "#38bdf8",
  success: "#34d399",
  error: "#fb7185",
};

const STATUS_LABEL: Record<NodeStatus, string> = {
  idle: "IDLE",
  processing: "PROCESSING",
  success: "SUCCESS",
  error: "RETRY / ERROR",
};

export const FlowSimulator: React.FC = () => {
  const [scenario, setScenario] = useState<ScenarioKey>("standard");
  const [stepIdx, setStepIdx] = useState(0);
  const [playing, setPlaying] = useState(false);
  const [nodeStates, setNodeStates] = useState<Record<NodeId, NodeStatus>>(INITIAL_NODE_STATES);
  const [activeEdge, setActiveEdge] = useState<{ id: string; color: string; multi: number } | null>(null);
  const [logs, setLogs] = useState<LogEntry[]>([]);
  const [sipOk, setSipOk] = useState(0);
  const [errors, setErrors] = useState(0);

  const timerRef = useRef<number | null>(null);
  const current = SCENARIOS[scenario];

  const reset = (nextScenario: ScenarioKey = scenario) => {
    if (timerRef.current) window.clearTimeout(timerRef.current);
    setScenario(nextScenario);
    setPlaying(false);
    setStepIdx(0);
    setNodeStates(INITIAL_NODE_STATES);
    setActiveEdge(null);
    setLogs([]);
    setSipOk(0);
    setErrors(0);
  };

  useEffect(() => {
    if (!playing) return;
    if (stepIdx >= current.steps.length) {
      setPlaying(false);
      return;
    }

    const s = current.steps[stepIdx];
    const color = s.kind === "error" ? "#fb7185" : s.tState === "success" ? "#34d399" : "#38bdf8";

    setActiveEdge({ id: s.edge, color, multi: s.multi ?? 1 });
    setNodeStates((prev) => ({ ...prev, [s.node]: s.state, [s.target]: s.tState }));
    if (s.sipInc) setSipOk((v) => v + s.sipInc!);
    if (s.errInc) setErrors((v) => v + s.errInc!);

    setLogs((prev) => [
      {
        id: stepIdx,
        tag: s.tag,
        time: new Date().toTimeString().slice(0, 8),
        msg: s.msg,
        payload: s.payload,
        tone: s.kind === "error" ? "error" : s.tag.includes("OK") || s.tag === "EXPORT" ? "success" : "info",
      },
      ...prev,
    ]);

    timerRef.current = window.setTimeout(() => setStepIdx((i) => i + 1), 1250);
    return () => {
      if (timerRef.current) window.clearTimeout(timerRef.current);
    };
  }, [playing, stepIdx, current]);

  const progress = Math.round((stepIdx / current.steps.length) * 100);

  const togglePlay = () => {
    if (stepIdx >= current.steps.length) {
      reset(scenario);
      window.setTimeout(() => setPlaying(true), 20);
      return;
    }
    setPlaying((p) => !p);
  };

  return (
    <section className="mx-auto flex w-full max-w-6xl flex-col gap-4 rounded-2xl border border-slate-700/60 bg-slate-950/95 p-5 text-slate-100 shadow-2xl">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-800 pb-4">
        <div>
          <h2 className="flex items-center gap-2.5 text-lg font-bold tracking-tight">
            <span className="h-2.5 w-2.5 rounded-full bg-sky-400 shadow-[0_0_12px_#38bdf8]" />
            SIP-Handler — Interactive Flow Simulator
          </h2>
          <p className="mt-0.5 text-xs text-slate-400">
            WPF (.NET 4.8) MVVM &bull; Ozeki VoIP SIP SDK &bull; Event-Chained Registration, Dialing &amp; Transfer
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          {["UDP / TCP SIP", "Task.Run Worker Pool", "Attend / Blind Transfer"].map((b) => (
            <span
              key={b}
              className="rounded-full border border-sky-400/25 bg-sky-500/10 px-2.5 py-1 text-[11px] font-semibold text-sky-200"
            >
              {b}
            </span>
          ))}
        </div>
      </header>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap gap-2">
          {(Object.keys(SCENARIOS) as ScenarioKey[]).map((key) => (
            <button
              key={key}
              onClick={() => reset(key)}
              className={`rounded-lg border px-3 py-1.5 text-xs font-semibold transition ${
                scenario === key
                  ? "border-sky-400 bg-sky-500/20 text-white shadow-[0_0_16px_rgba(56,189,248,0.2)]"
                  : "border-slate-700 bg-slate-900/80 text-slate-300 hover:border-sky-400/50"
              }`}
            >
              {SCENARIOS[key].label}
            </button>
          ))}
        </div>
        <div className="flex gap-2">
          <button
            onClick={togglePlay}
            className="rounded-lg bg-sky-400 px-4 py-1.5 text-xs font-bold text-slate-950 transition hover:brightness-110"
          >
            {playing ? "Pause" : stepIdx >= current.steps.length ? "Replay" : stepIdx > 0 ? "Resume" : "Play"}
          </button>
          <button
            onClick={() => reset(scenario)}
            className="rounded-lg border border-slate-700 bg-slate-900 px-3 py-1.5 text-xs font-semibold text-slate-200 hover:border-slate-500"
          >
            Reset
          </button>
        </div>
      </div>

      <div className="grid gap-4 lg:grid-cols-[1fr_320px]">
        <div className="overflow-hidden rounded-xl border border-slate-800 bg-slate-900/60">
          <div className="flex items-center justify-between border-b border-slate-800 px-4 py-2 text-[11px] uppercase tracking-wider text-slate-400">
            <span>{current.title}</span>
            <span>
              Step {stepIdx} / {current.steps.length}
            </span>
          </div>
          <div className="h-1 w-full bg-slate-800">
            <div
              className="h-full bg-gradient-to-r from-sky-400 to-violet-400 transition-all duration-300"
              style={{ width: `${progress}%` }}
            />
          </div>

          <svg viewBox="0 0 860 410" className="block w-full p-2">
            <defs>
              <filter id="sip-glow" x="-40%" y="-40%" width="180%" height="180%">
                <feGaussianBlur stdDeviation="3.5" result="b" />
                <feMerge>
                  <feMergeNode in="b" />
                  <feMergeNode in="SourceGraphic" />
                </feMerge>
              </filter>
            </defs>

            {EDGES.map((edge) => {
              const isActive = activeEdge?.id === edge.id;
              return (
                <g key={edge.id}>
                  <path
                    id={`tsx-edge-${edge.id}`}
                    d={edge.path}
                    fill="none"
                    stroke={isActive ? activeEdge.color : "rgba(148,163,184,0.28)"}
                    strokeWidth={isActive ? 2.6 : 1.8}
                    strokeDasharray={isActive ? undefined : "5 5"}
                    filter={isActive ? "url(#sip-glow)" : undefined}
                  />
                  {isActive &&
                    Array.from({ length: activeEdge.multi }).map((_, idx) => (
                      <circle key={`${stepIdx}-${idx}`} r="5.5" fill={activeEdge.color} filter="url(#sip-glow)">
                        <animateMotion
                          dur="0.72s"
                          begin={`${idx * 0.14}s`}
                          repeatCount="1"
                          fill="freeze"
                          path={edge.path}
                        />
                      </circle>
                    ))}
                </g>
              );
            })}

            {NODES.map((n) => {
              const status = nodeStates[n.id];
              const stroke = STATUS_STROKE[status];
              return (
                <g key={n.id} transform={`translate(${n.x}, ${n.y})`}>
                  <rect
                    width={n.w}
                    height={n.h}
                    rx={12}
                    fill="#0f172a"
                    stroke={stroke}
                    strokeWidth={status === "idle" ? 1.4 : 2.3}
                    filter={status !== "idle" ? "url(#sip-glow)" : undefined}
                  />
                  <text x={12} y={18} fill={stroke} fontSize={9.5} fontWeight={700} letterSpacing={0.5}>
                    {STATUS_LABEL[status]}
                  </text>
                  <text x={12} y={40} fill="#f1f5f9" fontSize={12} fontWeight={700}>
                    {n.title}
                  </text>
                  <text x={12} y={58} fill="#94a3b8" fontSize={10} fontFamily="ui-monospace, monospace">
                    {n.sub}
                  </text>
                </g>
              );
            })}
          </svg>

          <div className="flex flex-wrap items-center gap-4 border-t border-slate-800 px-4 py-2 text-[11px] text-slate-400">
            <span className="inline-flex items-center gap-1.5"><i className="h-2 w-2 rounded-full bg-slate-500" />Idle</span>
            <span className="inline-flex items-center gap-1.5"><i className="h-2 w-2 rounded-full bg-sky-400" />Processing</span>
            <span className="inline-flex items-center gap-1.5"><i className="h-2 w-2 rounded-full bg-emerald-400" />Success</span>
            <span className="inline-flex items-center gap-1.5"><i className="h-2 w-2 rounded-full bg-rose-400" />Retry / Error</span>
          </div>
        </div>

        <aside className="flex flex-col overflow-hidden rounded-xl border border-slate-800 bg-slate-900/60">
          <div className="flex items-center justify-between border-b border-slate-800 px-3.5 py-2 text-[11px] uppercase tracking-wider text-slate-400">
            <span>Live Event Log</span>
            <span>{logs.length} events</span>
          </div>
          <div className="flex max-h-[360px] flex-1 flex-col gap-2 overflow-y-auto p-3 font-mono">
            {logs.length === 0 ? (
              <p className="py-8 text-center font-sans text-xs text-slate-500">
                Press <strong>Play</strong> to trace sanitized packets through the real SIP-Handler pipeline.
              </p>
            ) : (
              logs.map((entry) => (
                <div
                  key={entry.id}
                  className={`rounded-lg border-l-2 bg-slate-950/80 p-2 text-[11px] ${
                    entry.tone === "error"
                      ? "border-rose-400"
                      : entry.tone === "success"
                        ? "border-emerald-400"
                        : "border-violet-400"
                  }`}
                >
                  <div className="flex justify-between text-[10px] text-slate-400">
                    <span>[{entry.tag}]</span>
                    <span>{entry.time}</span>
                  </div>
                  <p className="mt-0.5 text-slate-100">{entry.msg}</p>
                  <p className="mt-1 break-all text-[10px] text-sky-300">{entry.payload}</p>
                </div>
              ))
            )}
          </div>
          <div className="grid grid-cols-3 border-t border-slate-800 bg-slate-950/60 py-2.5 text-center">
            <div>
              <strong className="block text-sm text-white">{current.threads}</strong>
              <span className="text-[10px] uppercase tracking-wider text-slate-400">Threads</span>
            </div>
            <div>
              <strong className="block text-sm text-emerald-300">{sipOk}</strong>
              <span className="text-[10px] uppercase tracking-wider text-slate-400">200 OK</span>
            </div>
            <div>
              <strong className="block text-sm text-rose-300">{errors}</strong>
              <span className="text-[10px] uppercase tracking-wider text-slate-400">Errors</span>
            </div>
          </div>
        </aside>
      </div>
    </section>
  );
};

export default FlowSimulator;
