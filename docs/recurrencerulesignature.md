🗓️ Recurrence Signature Specification

A compact and consistent encoding system for representing recurrence rules (daily, weekly, monthly, yearly, etc.) in scheduling systems.

📘 Overview

Each recurrence rule is represented as a space-separated signature string:

<type> <interval> <pattern> [extra...]


Where:

type → recurrence type (once/daily/weekly/monthly/yearly)

interval → how often it repeats (every N days/weeks/months/years)

pattern → varies by type (days, weekdays, day of month, etc.)

extra → optional metadata like start/end dates

🧩 Type Reference
1️⃣ Type 1 — Once
1

Field	Description
type	1 = one-time event

Example

1


→ Occurs once, no recurrence.

2️⃣ Type 2 — Daily
2 <interval> <mode>

Field	Description
interval	every N days
mode	0 = all days, 1 = weekdays only (Mon–Fri)

Examples

Signature	Meaning
2 1 0	Every day
2 2 0	Every 2 days
2 1 1	Every weekday (Mon–Fri)
3️⃣ Type 3 — Weekly
3 <interval> <daysOfWeek>

Field	Description
interval	every N weeks
daysOfWeek	concatenated digits for weekdays (1–7 = Su–Sa or Mo–Su depending on convention)

Examples

Signature	Meaning
3 1 135	Every week on Sun, Tue, Thu
3 2 24	Every 2 weeks on Mon, Wed
3 1 7	Every Saturday

Tip: Use your preferred mapping
1=Sun, 2=Mon, 3=Tue, 4=Wed, 5=Thu, 6=Fri, 7=Sat
or
1=Mon, 7=Sun depending on locale.

4️⃣ Type 4 — Monthly
4 <interval> <mode> <pattern>

Field	Description
interval	every N months
mode	0 = by day number, 1 = by weekday position
pattern	depends on mode
Mode 0 → by day number
4 <interval> 0 <dayOfMonth>

Example	Meaning
4 1 0 15	Every month on 15th
4 2 0 1	Every 2 months on 1st
Mode 1 → by weekday position
4 <interval> 1 <weekPosition><dayOfWeek>

Example	Meaning
4 1 1 22	Every month on 2nd Monday
4 3 1 35	Every 3 months on 3rd Thursday

Week positions: 1=1st, 2=2nd, 3=3rd, 4=4th, 5=Last
DayOfWeek: 1–7 (Sun–Sat or Mon–Sun)

5️⃣ Type 5 — Yearly
5 <interval> <mode> <month> <pattern>

Field	Description
interval	every N years
mode	0 = by date, 1 = by weekday pattern
month	1–12
pattern	varies by mode
Mode 0 → fixed date
5 <interval> 0 <month> <dayOfMonth>

Example	Meaning
5 1 0 11 1	Every year on Nov 1
5 2 0 1 1	Every 2 years on Jan 1
Mode 1 → weekday pattern
5 <interval> 1 <month> <weekPosition><dayOfWeek>

Example	Meaning
5 1 1 1 14	Every year on 1st Thursday of January
5 1 1 3 22	Every year on 2nd Monday of March
5 1 1 11 47	Every year on 4th Saturday of November