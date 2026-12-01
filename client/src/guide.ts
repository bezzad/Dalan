// CLI-38: what the guides share. The bot and site guides are setup flows (setupFlow.ts, setupGuides.ts, CLI-111; the keep-running
// file is botService, CLI-148); the login guide (loginGuide.ts) is a stepper of GuideStep.

export interface Sample { name: string; code: string }
export interface GuideStep { title: string; text: string; code?: string; samples?: Sample[] }
