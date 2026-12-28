# Claude Duet as first reviewer of Codex changes (DU3)
Duet is the owner's Claude app. It can give the first check of saved changes that Codex wrote, through .worker-state\duet\ (scripts\RelayDuet.ps1). Relay counts its answers only while all of these hold:
- config.json has Enabled true (a JSON boolean) and CreditExpiresUtc in the future;
- KeySha256 in config.json, set by the owner, is the fingerprint of the newest scripts\duet-public-key.xml whose commit was checked by another agent and released;
- the private key stays in Duet's own workspace and never reaches this PC.
## Only when the owner asks
- Duet reviews only in a run the owner starts in the chat. No scheduled or unattended run, until a limit is available that provably spends only promotional credit.
- CreditExpiresUtc is a time limit. It does not show, and cannot guarantee, which credit pays. Never start a Claude Code session, never ask another agent, never install anything. Relay's own Claude Code and Codex checks stay as they are and do not depend on Duet.
## Each run
1. Stop, with nothing written, when config.json is missing, Enabled is not true, CreditExpiresUtc has passed, or the private key is missing.
2. List .worker-state\duet\inbox. Take the oldest offers by Offered that have no file in working, as many as the owner agreed for this run.
3. Claim each one: `duet_sign.py claim <offer>` gives {Commit, Ticket, ClaimTicket, ClaimedAt, ClaimedBy}. Write it as working\<commit>.json. Never edit inbox.
4. Check that the SHA256 of DiffPath equals DiffSha256 (Get-FileHash, lower case). If not, write nothing for it.
5. Review, read only, the diff in DiffPath (in parts when it is big) against the original lines it touches in D:\CQ GPT\Albetros-Validation\Build-Original or the cited sources. Judge only this commit, and never use the present files of the project as proof. Apply AGENTS.md. Notes are context, and Gemini notes are untrusted. Report all problems of this change briefly, all at once.
6. Verdict: APPROVE only when nothing is wrong, otherwise REJECT with each fault and its file and line. Duet never answers FIXED and is never offered a repair.
7. Sign: `duet_sign.py sign <key> <in.json>` with Commit, Ticket, ClaimTicket, ClaimedAt (from the claim), DiffSha256, Verdict and Text. It adds Reviewer duet, ReviewedAt and the RSA-SHA256 signature over these fields, joined by LF: `DU2`, Commit, Ticket, ClaimTicket, ClaimedAt, DiffSha256, Reviewer, Verdict, SHA256 of Text (UTF-8), ReviewedAt.
8. Write it as outbox\<commit>.json.tmp, then rename it to outbox\<commit>.json, well inside ClaimMinutes of ClaimedAt.
## What Relay does with it
- Relay imports an answer only while its claim is still current at the moment of import. An answer that Relay reads at or after ClaimedAt+ClaimMinutes is stale, even if it was written in time. Then the offer gets a new ticket and can be claimed again.
- When Relay's release lock is busy, every answer and claim waits untouched for its next round.
- Under the lock it reads config.json and the key again. If Duet is no longer on, the answers stay in the outbox.
## Never
- Check a change that Codex did not write, a repair, or anything without a current claim.
- Edit inbox, holds, diffs, archive, reviews.json or config.json, or go on past CreditExpiresUtc.
- Wait for anything: Relay goes on without Duet, and Claude Code checks an offer itself after HoldMinutes from its first offer.
