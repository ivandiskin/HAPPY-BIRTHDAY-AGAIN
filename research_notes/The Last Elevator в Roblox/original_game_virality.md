# The Last Elevator (最後のエレベーター, Hirako): the original game, its virality, and what the author permits

Research date: 2026-12-26 (about 15:00-16:00 UTC). Labels used below: [PRIMARY] = official site, Poki page, or platform data read directly; [PRESS] = games media; [SEO/FAN] = fan wiki, clone or SEO site, low reliability.

## 1. What is it: release date, developer, platforms, languages?

### Takeaway
A free one-button browser horror game released 13 Dec 2026 by Japanese solo developer Hirako. It is officially available in two places: tesaguridesu.com and, since about 23 Dec, Poki. No official Steam, mobile or Roblox version was found.

### Cited Findings
- Released 2026-12-13; free; 1 player; about 3 minutes per play; phone, tablet and PC browsers; Japanese, English, Korean, Simplified and Traditional Chinese [PRIMARY] — [official guide page](https://tesaguridesu.com/guide/ja/fiftieth-floor)
- The official guide page itself links to the Poki version [PRIMARY] — [official guide page](https://tesaguridesu.com/guide/ja/fiftieth-floor)
- **The Poki version is official**: "This is the official version of The Last Elevator, made in partnership with the original creator." [PRIMARY] — [Poki](https://poki.com/en/g/the-last-elevator)
- Poki page metadata: published 2026-12-23, modified 2026-12-24, rating 4.58 from 7,006 votes (read 2026-12-26) [PRIMARY] — [Poki](https://poki.com/en/g/the-last-elevator)
- The game on the author's own site now uses Poki's SDK, which may show video ads before replays. The site also runs Google AdSense. The privacy policy was last updated 2026-12-26 [PRIMARY] — [operator page](https://tesaguridesu.com/pages/about)
- Generative AI is used in making the games and the site; the operator reviews what is published [PRIMARY] — [operator page](https://tesaguridesu.com/pages/about)
- Developer background: former game programmer, later a vending-machine restocker, now a care worker; builds games in Unity with generative AI; first public release 21 Oct 2026, 13 free games since [PRESS] — [Business Next, 16 Dec](https://www.bnext.com.tw/article/93532/the-last-elevator-browser-horror-game-hirako)
- No Steam version or standalone app as of 16 Dec. Hirako has said they plan to sell games on Steam, but that refers to a different, unannounced title [PRESS] — [Business Next, 16 Dec](https://www.bnext.com.tw/article/93532/the-last-elevator-browser-horror-game-hirako); same as of 25 Dec [SEO/FAN] — [HintDex](https://www.hintdex.com/the-last-elevator/official-game/)
- Unrelated works with the same name exist, including a Windows Unity horror game on itch.io [SEO/FAN] — [HintDex](https://www.hintdex.com/the-last-elevator/official-game/). A "Saigon" elevator-operator narrative game is also mixed into some wiki pages — [thelastelevator.shop review](https://www.thelastelevator.shop/en/reviews/the-last-elevator-review)

### Inferences
- The author is already monetising (AdSense, Poki ads) and has a commercial partner, so the IP is not abandoned. A Roblox deal is conceivable, but nothing indicates one.

### Gaps
- Terms of the Poki deal (exclusivity, sublicensing) are not public.
- Hirako's X timeline could not be read (x.com returned HTTP 402), so later announcements made only on X may be missing.

## 2. How does it play, and what makes it work?

### Takeaway
At each stop the doors open and the player decides when to press CLOSE: after humans board, before a monster does. It works because the rule is understood from an 18-second clip and waiting to help conflicts with closing to survive. Depth is thin: about 3 minutes per run, one button, and closing on everyone is a viable escape.

### Cited Findings
**Controls and rules**
- Only control is CLOSE (click or Space; tap at bottom right on phones). Doors open automatically and the lift will not leave until CLOSE is pressed, even on empty floors. One monster aboard ends the game. Up to 15 people can be rescued [PRIMARY] — [official guide](https://tesaguridesu.com/guide/ja/fiftieth-floor)
- Three encounter classes: ordinary people, monsters, and people being pursued by a monster [PRESS] — [Denfaminicogamer, 14 Dec](https://news.denfaminicogamer.jp/news/261214c)
- Monsters approach at different speeds and some look almost human [PRESS] — [Famitsu, 14 Dec](https://www.famitsu.com/article/202612/97317)

**Floor structure**
- Floor 48 is always one ordinary worker; floor 45 is always a disguised mimic; stops from floor 44 down are shuffled [SEO/FAN, the site's own testing] — [webplayguide](https://webplayguide.com/guides/last-elevator.html). Floors 48 and 45 were also consistent in another wiki's tests — [Gamerch](https://gamerch.com/last-elevator/1042274). GameWith confirms most floors vary per run [PRESS] — [GameWith](https://gamewith.jp/gamedb/19566/articles/67285)
- Seven patterns [SEO/FAN] — [webplayguide](https://webplayguide.com/guides/last-elevator.html):
  1. Normal survivors (including one group of 2 and one of 3; older people walk slower)
  2. Solo disguised mimic, on a clock of about 4 seconds
  3. Real chase: 1-3 humans plus a pursuer
  4. Infiltrator: a mimic walking behind a real human
  5. Fake chase: the front runner is also a mimic
  6. Late survivor from a left side room, about 2 seconds after the doors open, once per run
  7. Empty floor or ambush: a giant dropping from the ceiling, or something bursting from a right-hand door
- Tells: twisted neck, gaping black mouth, spiral face, deformed head, distorted face or veil on a guard [SEO/FAN] — [webplayguide](https://webplayguide.com/guides/last-elevator.html)
- Full door closure takes about 1.45 seconds, but most threats are blocked at about two-thirds closed. Sound is off by default [vendor blog] — [dev.to / Lumio](https://dev.to/lumiogames/how-a-one-button-browser-horror-game-hit-237m-views-overnight-design-distribution-teardown-dhd)

**Endings**
- 15/15 "everyone survived"; 0-14 "you escaped"; monster aboard = game over. Zero rescues still counts as an escape [SEO/FAN] — [Gamerch](https://gamerch.com/last-elevator/1042274)

**Difficulty**
- PEMO's editors died on floors 45 and 44, then reached floor 34 with 3 rescued. Of 100 result posts they sampled on X, 87 were full rescues and 13 had 14 saved; PEMO notes failed runs go unshared, so the sample is biased — [PEMO, 14 Dec](https://pemo.jp/last-elevator/)

**Why it spread (editorial opinion)**
- GameWith's reasons: an 18-second video explains the rule; wanting to close clashes with wanting to help; you cannot look away; it is instantly playable from the link; the result card is shareable — [GameWith, 15 Dec](https://gamewith.jp/gamedb/19566/articles/67285)

**Criticism**
- One blogger: closing immediately on every floor was their best strategy, which undercuts the rescue premise; doors feel slow relative to monsters; Space can trigger an accidental restart — [note.com, 14 Dec](https://note.com/0217_245/n/n63c92310a241)
- A fan-wiki review: patterns become predictable after a few failures, and AI-made graphics and code raise questions [SEO/FAN] — [thelastelevator.shop](https://www.thelastelevator.shop/en/reviews/the-last-elevator-review)
- "is the last elevator ai" and "the last elevator ai" are among the top related searches [PRIMARY] — [Google Trends](https://trends.google.com/trends/explore?date=today%201-m&q=the%20last%20elevator)

### Inferences
- Replay value rests on chasing 15/15. There is no progression, no multiplayer and no unlocks in the sources reviewed. Any longer-lived version would have to add these.

### Gaps
- No retention or average-session data. No professional critic reviews found. Reddit was not checked directly.

## 3. How viral is it? Hard numbers with dates

### Takeaway
Genuinely viral: 12.35M+ views on the launch post within two days, 3.5M plays on the author's own counter in 13 days, and many YouTube videos above 1M views in Japanese, French and Indonesian.

### Cited Findings
**Launch post on X (cumulative views)**
| When | Views | Likes | Source |
|---|---|---|---|
| 14 Dec, 08:13 JST | ~2.04M | ~21,674 | [note.com](https://note.com/0217_245/n/n63c92310a241) |
| 14 Dec, 08:10 (stated as CST) | 2.37M | 24,639 | [dev.to](https://dev.to/lumiogames/how-a-one-button-browser-horror-game-hit-237m-views-overnight-design-distribution-teardown-dhd) |
| 14 Dec, night | 8.13M | 54,971 | [PEMO](https://pemo.jp/last-elevator/) |
| 15 Dec, morning | 12.35M+ | ~69,000 | [GameWith](https://gamewith.jp/gamedb/19566/articles/67285) |

The widely repeated "2.37M views" is only an early snapshot. No figure after 15 Dec was found.

**Plays on the author's site (cumulative; official counter unless noted)**
| Counter time (JST) | Plays | Approx. plays/day since previous row | Source |
|---|---|---|---|
| 14 Dec 14:00 | 100,304 | - | [PixMofu](https://pixmofu.com/articles/saigo-no-elevator-browser-horror-close-button) |
| 15 Dec 11:00 | 541,543 | ~504k | [GameWith](https://gamewith.jp/gamedb/19566/articles/67285) |
| 15 Dec 22:00 | 827,965 | ~625k | [Wayback copy](https://web.archive.org/web/20261215132056/https://tesaguridesu.com/) |
| 17 Dec 19:00 | 1,790,439 | ~513k | [Wayback copy](https://web.archive.org/web/20261217104352/https://tesaguridesu.com/) |
| 22 Dec 06:00 | 2,906,097 | ~250k | [Wayback copy](https://web.archive.org/web/20261221214108/https://tesaguridesu.com/) |
| 23 Dec 16:00 | 3,184,021 | ~196k | [Wayback copy](https://web.archive.org/web/20261223070640/https://tesaguridesu.com/) |
| 25 Dec 19:00 | 3,468,077 (as read by a fan site) | ~134k | [HintDex](https://www.hintdex.com/the-last-elevator/official-game/) |
| 27 Dec 00:00 | 3,508,139 | ~33k | [official site](https://tesaguridesu.com/) |

The plays/day column is my arithmetic from the two adjacent rows.

**YouTube (views read directly 26 Dec 2026)**
- Japanese: Gatchman 1.46M (posted 14 Dec JST) — [video](https://www.youtube.com/watch?v=xuhOO9kWRFo); Retort 607k — [video](https://www.youtube.com/watch?v=frwVS8lzGUw); Pocky 552k — [video](https://www.youtube.com/watch?v=Mw_vy_MHvWU)
- Japanese vertical livestreams reach 3-4M: shoki 3.71M — [video](https://www.youtube.com/watch?v=Zi_G6VcLvgA); Sakito 3.89M — [video](https://www.youtube.com/watch?v=LY6CBT5-vUk); Agares 3.13M from a channel with 10.5k subscribers — [video](https://www.youtube.com/watch?v=v0amFIdajao)
- Japanese Shorts: two at 5.7M and 5.5M (11-12 days old) — [Short](https://www.youtube.com/shorts/mnUO4iy_DK8), [YouTube search](https://www.youtube.com/results?search_query=%E6%9C%80%E5%BE%8C%E3%81%AE%E3%82%A8%E3%83%AC%E3%83%99%E3%83%BC%E3%82%BF%E3%83%BC)
- French: Squeezie Gaming (5.11M subs) 1.05M, 15 Dec — [video](https://www.youtube.com/watch?v=NwwihCSEZw0)
- Indonesian: Windah Basudara (21.3M subs) 1.19M, 19 Dec — [video](https://www.youtube.com/watch?v=HGxBor8Fi4o); MiawAug (26.1M subs) 674k, 24 Dec — [video](https://www.youtube.com/watch?v=CD4mU_049Uw)
- English: Kubz Scouts (6.8M subs) 684k, 14 Dec, one of 4 games in the video — [video](https://www.youtube.com/watch?v=ei_FC5G78k8); ManlyBadassHero 412k — [video](https://www.youtube.com/watch?v=27ZVgA685Pk); xKarutaClanx 325k — [video](https://www.youtube.com/watch?v=CD4SJb7EdEo)
- Korean: 수탉 432k (about 25 Dec) — [video](https://www.youtube.com/watch?v=vlXHwKp8ZuM)
- Russian: windy31 455k — [video](https://www.youtube.com/watch?v=y7PoptmEh0g); arkis 134k — [video](https://www.youtube.com/watch?v=Xivnxk-vd3M)

**Press**
- Japan: Famitsu, Denfaminicogamer, GameWith (links above). Taiwan: [4Gamers](https://www.4gamers.com.tw/news/detail/83972/the-last-elevator-free-browser-horror-game), [Business Next](https://www.bnext.com.tw/article/93532/the-last-elevator-browser-horror-game-hirako). Thailand: [Thisisgame Thailand](https://thisisgamethailand.com/news/the-last-elevator-roblox-trend/)

### Inferences
- Livestream view counts in the millions on tiny channels probably reflect the vertical live feed, not audience loyalty. They show algorithmic pull for the topic rather than fan demand.

### Gaps
- TikTok and Twitch figures were not obtained. Poki does not publish play counts.
- The largest English horror channels: the most-viewed recent Markiplier upload and three CaseOh uploads that YouTube returned for this search list other games in their descriptions. I found no evidence they have covered this game, but did not check their full channels.

## 4. Geography: Japan/Asia only, or global? Roblox audience?

### Takeaway
Global, in two waves: Japan first (peak 17 Dec), then an English-spelled wave from 20 Dec, strongest per capita in Southeast Asia, Mongolia, Iraq and the CIS. The Roblox audience is already being served by Roblox versions.

### Cited Findings
- Google Trends, web, past month, English term "the last elevator": highest relative interest in Myanmar 100, Mongolia 92, Philippines 75, Iraq 54, Laos 52, Thailand 44, Azerbaijan 31, Kazakhstan 28, Malaysia 26; also Vietnam 21, Türkiye 19, Russia 14, Indonesia 13 (read 26 Dec) [PRIMARY] — [Google Trends](https://trends.google.com/trends/explore?date=today%201-m&q=the%20last%20elevator)
- "Playing The Last Elevator In Roblox" by Roblox Cutie (71.8k subs): 1.05M views, streamed 22 Dec — [video](https://www.youtube.com/watch?v=l0yiTljnRVE)
- Thai streamer KinoHed (91.7k subs), titled "The Last Elevator | Roblox": 510k views roughly 12 hours after streaming, 25-26 Dec — [video](https://www.youtube.com/watch?v=YCPpcM62gPk)
- MiawAug paired the game with a Roblox title (Anomaly Airlines) in one video — [video](https://www.youtube.com/watch?v=CD4mU_049Uw)
- Thisisgame Thailand (26 Dec) reports the Roblox search page for the name is already full of similar maps, naming [DESCENT: NIGHT SHIFT](https://www.roblox.com/games/73306867065486) and [The Final Elevator](https://www.roblox.com/games/74003977435793), both listing co-op for up to 6. It says no link to or permission from the original developer is confirmed [PRESS] — [Thisisgame Thailand](https://thisisgamethailand.com/news/the-last-elevator-roblox-trend/)
- The search phrase "last elevator roblox" is negligible next to "the last elevator": 0 on web over the past 7 days, 0-1 on YouTube over the past month [PRIMARY] — [Google Trends](https://trends.google.com/trends/explore?date=today%201-m&gprop=youtube&q=the%20last%20elevator,last%20elevator%20roblox)

### Inferences
- The strongest regions are mobile-heavy and, as far as I know, lower-spending per user on Roblox. That last point is background knowledge, not something sourced here.
- The near-zero "roblox" phrase does not show a lack of demand, since Roblox players search inside Roblox.

### Gaps
- Trends geography is relative to each country's own search volume, not absolute audience.
- Visits and concurrent players for the Roblox versions were outside this scope.

## 5. Trajectory as of 26 December: growing, peaking or declining?

### Takeaway
Past the peak but not dead. Japan peaked 17 Dec and is at about a third of that. The global English wave peaked 21 Dec, had a second bump on 24 Dec, and sits at roughly two-thirds of peak.

### Cited Findings
Google Trends daily index [PRIMARY], read 26 Dec (last day partial). Each column is scaled to its own peak, so columns are not comparable with each other:
| Date | Worldwide "the last elevator" | US "the last elevator" | Japan "最後のエレベーター" | YouTube search, worldwide |
|---|---|---|---|---|
| 14 Dec | 2 | 4 | 54 | 3 |
| 17 Dec | 9 | 6 | 100 | 5 |
| 19 Dec | 11 | 8 | 88 | 7 |
| 20 Dec | 49 | 47 | 80 | 41 |
| 21 Dec | 100 | 100 | 65 | 100 |
| 22 Dec | 86 | 79 | 48 | 75 |
| 23 Dec | 69 | 50 | 41 | 43 |
| 24 Dec | 87 | 59 | 37 | 51 |
| 25 Dec | 70 | 52 | 34 | 41 |
| 26 Dec (partial) | 68 | 54 | 37 | 34 |

Source: [Google Trends](https://trends.google.com/trends/explore?date=today%201-m&q=the%20last%20elevator)
- The author's own counter slowed from about 500-600k plays/day (15-17 Dec) to about 134k/day (23-25 Dec) and about 33k/day over the last 29 hours (table in section 3).
- Similar follow-up games are already drawing views. "Open Slowly" (ゆっくり開けてください, by CeWi) is a door-screening browser horror announced on X — [X post](https://x.com/cewi29359/status/2133890270102229439). A video covering it and a "cat elevator" parody got 160k views in about 2 days and describes them as similar to The Last Elevator — [video](https://www.youtube.com/watch?v=LyE5lkIuIPo)

### Inferences
- The last drop in the counter (134k to 33k/day) overstates the decline. Search interest was roughly flat over the same days, while Poki launched on 23 Dec and gathered 7,000 ratings. Plays have probably moved to Poki. The counter may also behave differently since the Poki SDK was added; I could not verify this.
- The trend is shifting from this one title to the format "let only humans in". A clone tied to the exact name is on a decaying curve; the format may last longer.
- This is a 13-day-old trend during school holidays in many countries, so extrapolation is uncertain. January is a likely point for a further drop.

### Gaps
- No Poki play data, so total current daily plays are unknown.

## 6. Web clones and lookalikes: how many, how fast? Is Poki official?

### Takeaway
At least nine sites with the game's name in the domain exist, and those with a readable registration date were registered 16-22 Dec, 3 to 9 days after release. Poki is official; the others found are not.

### Cited Findings
Domain registration dates from public RDAP records (read 26 Dec):
| Domain | Registered (UTC) | What it is |
|---|---|---|
| [thelastelevator.wiki](https://rdap.org/domain/thelastelevator.wiki) | 16 Dec | fan wiki |
| [thelastelevatorgame.com](https://rdap.org/domain/thelastelevatorgame.com) | 17 Dec | "play free online" site |
| [lastelevatorgame.com](https://rdap.org/domain/lastelevatorgame.com) | 18 Dec | guide site |
| [thelastelevator.xyz](https://rdap.org/domain/thelastelevator.xyz) | 19 Dec | guide site |
| [thelastelevator.shop](https://rdap.org/domain/thelastelevator.shop) | 20 Dec | fan wiki |
| [thelastelevator.co](https://rdap.org/domain/thelastelevator.co) | 21 Dec | "play free" site |
| [lastelevator.com](https://rdap.org/domain/lastelevator.com) | 21 Dec | "play free" site |
| [lastelevator.app](https://rdap.org/domain/lastelevator.app) | 22 Dec | not opened |
| [thelastelevator.space](https://rdap.org/domain/thelastelevator.space) | 22 Dec | not opened |

- thelastelevator.org hosts "Night Relay", an independent game "inspired by Hirako's The Last Elevator". It adds Practice, Daily Shift (global ranking) and Endless modes — [thelastelevator.org](https://thelastelevator.org/). Its registration date was not readable.
- lastelevator.com says it is not affiliated with Hirako, and warns that Steam, Roblox, itch.io or app store listings with the name are not the original [SEO/FAN] — [lastelevator.com](https://lastelevator.com/where-to-play)
- [ai-game.io](https://ai-game.io/games/the-last-elevator) also lists the game. Whether it embeds the original or hosts a copy was not checked.

### Inferences
- Copycats arrived within days, and at least one already differentiates with daily and endless modes. A plain 1:1 port has no novelty left.

### Gaps
- The count is a minimum based on search results, not a full census. I did not test which sites embed the original and which run their own build.

## 7. What does the author permit? (streaming, clones, derivatives, ports)

### Takeaway
Streaming and monetised videos are explicitly allowed. Redistributing the game or reusing its images, audio, music or 3D models is explicitly prohibited. Fan games, ports and games "based on" it are not addressed at all, so there is no permission to rely on.

### Cited Findings
All from the official "game streaming and video guidelines" [PRIMARY] — [guidelines](https://tesaguridesu.com/guidelines/ja):
- Allowed without asking: streams, let's plays, shorts, full playthroughs with endings, thumbnails, platform monetisation. Credit is optional.
- Prohibited: reposting, copying, redistributing or selling the game; extracting images, audio, BGM or 3D models to use or distribute as assets; presenting the game as your own; wording that suggests official endorsement.
- Contact required first: selling products that use the game; corporate advertising or promotion.
- Rights remain with Hirako or other rights holders; the guidelines waive no copyright.
- Derivative works, fan games, clones, ports and embedding are not mentioned.
- Contact channel: the [contact page](https://tesaguridesu.com/pages/contact). The operator page lists @hirakogames as the only account and says nothing about unofficial copies — [operator page](https://tesaguridesu.com/pages/about)

### Inferences (not legal advice)
- An original Roblox game using the general idea (screening who enters a lift) with its own name, art, sound, characters and level patterns is much safer than one that uses the title, copied assets or "official" wording.
- Asking Hirako for permission is cheap and there is a public contact page. The Poki partnership shows willingness to license, but may also restrict it.

### Gaps
- No public statement by Hirako on clones, Roblox versions or takedowns was found. Their X posts could not be read, so this is "not found", not "does not exist".
