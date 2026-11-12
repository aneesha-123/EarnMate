import type { NotificationListItem } from '../../services/notificationService'

export type NotificationAudience = 'student' | 'employer'

/**
 * Maps ReferenceType/ReferenceId onto existing app routes only.
 * Returns null when no real destination exists (no fake paths).
 */
export function resolveNotificationPath(
  notification: Pick<NotificationListItem, 'type' | 'referenceType' | 'referenceId'>,
  audience: NotificationAudience,
): string | null {
  const referenceType = (notification.referenceType ?? '').trim().toLowerCase()
  const type = (notification.type ?? '').trim().toLowerCase()
  const referenceId =
    typeof notification.referenceId === 'number' && notification.referenceId > 0
      ? notification.referenceId
      : null

  if (audience === 'student') {
    if (
      referenceType === 'shiftapplication' ||
      type === 'shiftoffer' ||
      type === 'applicationoffer' ||
      type === 'shifthired' ||
      type === 'applicationhired' ||
      type === 'applicationrejected' ||
      type === 'attendancecheckin' ||
      type === 'shiftreminder'
    ) {
      return '/student/applications'
    }

    if (
      referenceType === 'shift' ||
      type === 'shiftupdated' ||
      type === 'shiftapplication' ||
      type === 'applicationsubmitted'
    ) {
      return type === 'shiftupdated' ? '/student/applications' : '/student/jobs'
    }

    return null
  }

  if (referenceType === 'shift' && referenceId != null) {
    return `/employer/shifts/${referenceId}/edit`
  }

  if (
    referenceType === 'shiftapplication' ||
    type === 'shiftapplication' ||
    type === 'applicationsubmitted' ||
    type === 'offeraccepted' ||
    type === 'shiftoffer' ||
    type === 'applicationoffer' ||
    type === 'shifthired' ||
    type === 'applicationhired'
  ) {
    return '/employer/candidates'
  }

  if (referenceType === 'shift' || type === 'shiftreminder' || type === 'shiftupdated') {
    return '/employer/roster'
  }

  return null
}
