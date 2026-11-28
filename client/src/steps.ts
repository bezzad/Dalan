// CLI-64: which guide steps are done, from what the server says. Pure, so tests run without a browser.

export type StepState = "done" | "current" | "todo";

/** CLI-64: a done step stays done; the first step not done is the current one; the rest wait. */
export function stepStates(done: boolean[]): StepState[] {
  const current = done.indexOf(false);
  return done.map((isDone, i) => isDone ? "done" : i === current ? "current" : "todo");
}

/**
 * CLI-64: what the stepper shows as done. "Next" (`pressed`) counts only for a step the server cannot know
 * (beyond the `server` list); a step the server knows is done only by the server.
 */
export function stepsDone(server: boolean[], pressed: boolean[]): boolean[] {
  return pressed.map((next, i) => i < server.length ? server[i] === true : next);
}
