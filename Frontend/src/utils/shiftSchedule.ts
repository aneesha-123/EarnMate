/** Local wall-clock ISO without Z, so SQL datetime2 keeps the shop's chosen time. */
export function toLocalIso(date: Date) {
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  const hour = String(date.getHours()).padStart(2, '0')
  const minute = String(date.getMinutes()).padStart(2, '0')
  const second = String(date.getSeconds()).padStart(2, '0')
  return `${year}-${month}-${day}T${hour}:${minute}:${second}`
}

export function todayInputValue() {
  const now = new Date()
  const month = String(now.getMonth() + 1).padStart(2, '0')
  const day = String(now.getDate()).padStart(2, '0')
  return `${now.getFullYear()}-${month}-${day}`
}

/** Read date/time inputs from an API DateTime string without timezone shifting. */
export function partsFromApiDateTime(value: string) {
  const match = value.match(/^(\d{4})-(\d{2})-(\d{2})[T ](\d{2}):(\d{2})/)
  if (match) {
    return {
      date: `${match[1]}-${match[2]}-${match[3]}`,
      time: `${match[4]}:${match[5]}`,
    }
  }
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) {
    return { date: todayInputValue(), time: '16:30' }
  }
  return {
    date: `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`,
    time: `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`,
  }
}

export function customWindow(date: string, startTime: string, endTime: string) {
  const [year, month, day] = date.split('-').map(Number)
  const [startHour, startMinute] = startTime.split(':').map(Number)
  const [endHour, endMinute] = endTime.split(':').map(Number)
  const start = new Date(year, month - 1, day, startHour, startMinute, 0, 0)
  const end = new Date(year, month - 1, day, endHour, endMinute, 0, 0)
  if (Number.isNaN(start.getTime()) || Number.isNaN(end.getTime())) {
    throw new Error('Choose a valid date and time.')
  }
  if (end <= start) {
    throw new Error('End time must be after start time.')
  }
  const hours = (end.getTime() - start.getTime()) / (1000 * 60 * 60)
  return { startsAt: toLocalIso(start), endsAt: toLocalIso(end), hours }
}

export function formatClockLabel(value: string) {
  const [hourText, minuteText] = value.split(':')
  const hour = Number(hourText)
  const minute = Number(minuteText)
  if (Number.isNaN(hour) || Number.isNaN(minute)) return value
  const suffix = hour >= 12 ? 'PM' : 'AM'
  const twelve = hour % 12 || 12
  return `${twelve}:${String(minute).padStart(2, '0')} ${suffix}`
}

export function formatCustomLabel(date: string, startTime: string, endTime: string) {
  const [year, month, day] = date.split('-').map(Number)
  const when = new Date(year, month - 1, day)
  if (Number.isNaN(when.getTime())) return 'Custom schedule'
  const dateLabel = when.toLocaleDateString('en-IN', {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
  })
  return `${dateLabel} · ${formatClockLabel(startTime)} – ${formatClockLabel(endTime)}`
}

/** Format API datetime using the stored wall-clock digits (no UTC shift). */
export function formatShiftDateTime(value: string) {
  const parts = partsFromApiDateTime(value)
  const [year, month, day] = parts.date.split('-').map(Number)
  const when = new Date(year, month - 1, day)
  if (Number.isNaN(when.getTime())) return value
  const dateLabel = when.toLocaleDateString('en-IN', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  })
  return `${dateLabel}, ${formatClockLabel(parts.time)}`
}

export function formatShiftWhen(value: string) {
  const parts = partsFromApiDateTime(value)
  const [year, month, day] = parts.date.split('-').map(Number)
  const when = new Date(year, month - 1, day)
  if (Number.isNaN(when.getTime())) return value
  const dateLabel = when.toLocaleDateString(undefined, {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
  })
  return `${dateLabel}, ${formatClockLabel(parts.time)}`
}

export function formatShiftDateOnly(value: string) {
  const parts = partsFromApiDateTime(value)
  const [year, month, day] = parts.date.split('-').map(Number)
  const when = new Date(year, month - 1, day)
  if (Number.isNaN(when.getTime())) return value
  return when.toLocaleDateString(undefined, {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: 'numeric',
  })
}

export function formatShiftTimeOnly(value: string) {
  return formatClockLabel(partsFromApiDateTime(value).time)
}

export function shiftHoursFromApi(startsAt: string, endsAt: string) {
  const start = partsFromApiDateTime(startsAt)
  const end = partsFromApiDateTime(endsAt)
  const [sy, sm, sd] = start.date.split('-').map(Number)
  const [ey, em, ed] = end.date.split('-').map(Number)
  const [sh, smin] = start.time.split(':').map(Number)
  const [eh, emin] = end.time.split(':').map(Number)
  const startMs = new Date(sy, sm - 1, sd, sh, smin, 0, 0).getTime()
  const endMs = new Date(ey, em - 1, ed, eh, emin, 0, 0).getTime()
  if (Number.isNaN(startMs) || Number.isNaN(endMs)) return 0
  return (endMs - startMs) / (1000 * 60 * 60)
}

export function formatShiftRange(startsAt: string, endsAt: string) {
  const start = partsFromApiDateTime(startsAt)
  const end = partsFromApiDateTime(endsAt)
  const [year, month, day] = start.date.split('-').map(Number)
  const when = new Date(year, month - 1, day)
  const dateLabel = when.toLocaleDateString(undefined, {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
  })
  return `${dateLabel}, ${formatClockLabel(start.time)} – ${formatClockLabel(end.time)}`
}
