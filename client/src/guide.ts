// CLI-38: what the guides share. The bot and site guides are setup flows (setupFlow.ts, setupGuides.ts, CLI-111); the
// login guide (loginGuide.ts) is a stepper of GuideStep.

export interface Sample { name: string; code: string }
export interface GuideStep { title: string; text: string; code?: string; samples?: Sample[] }

/** CLI-38: keeps the bot running on Linux after a restart or a log out, with the token outside the code. */
export const botServiceCode = `mkdir -p ~/.config/systemd/user
echo "BOT_TOKEN=<token>" > ~/.config/my-bot.env && chmod 600 ~/.config/my-bot.env
cat > ~/.config/systemd/user/my-bot.service <<'EOF'
[Service]
WorkingDirectory=%h/my-bot
EnvironmentFile=%h/.config/my-bot.env
ExecStart=/usr/bin/python3 bot.py
Restart=always

[Install]
WantedBy=default.target
EOF
systemctl --user enable --now my-bot
loginctl enable-linger "$USER"
journalctl --user -u my-bot -f`;
