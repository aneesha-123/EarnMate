import { apiClient } from '../api/client'
import { apiRoutes } from '../api/routs'

type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export type LookupItem = { id: number; name: string }

export type HourlyRate = { id: number; amount: number; isRecommended: boolean }

export type SaveShiftBody = {
  shiftRoleId: number
  studentsNeeded: number
  floorStation: string
  startsAt: string
  endsAt: string
  isUrgent: boolean
  hourlyRateId: number
  skillIds: number[]
  radiusKm: number
}

export type ShiftDraft = {
  id: number
  shiftRoleName: string | null
  hourlyRateAmount: number
  escrowAmount: number | null
  status: string
}

async function readData<T>(promise: Promise<{ data: ApiResponse<T> }>, fallback: string): Promise<T> {
  const response = await promise
  if (!response.data.success || response.data.data == null) {
    throw new Error(response.data.message || fallback)
  }
  return response.data.data
}

export function getShiftRoles() {
  return readData(
    apiClient.get<ApiResponse<LookupItem[]>>(apiRoutes.shiftRoles),
    'Shift roles could not be loaded.',
  )
}

export function getSkills() {
  return readData(
    apiClient.get<ApiResponse<LookupItem[]>>(apiRoutes.skills),
    'Skills could not be loaded.',
  )
}

export function getHourlyRates() {
  return readData(
    apiClient.get<ApiResponse<HourlyRate[]>>(apiRoutes.hourlyRates),
    'Hourly rates could not be loaded.',
  )
}

export function saveShiftDraft(body: SaveShiftBody) {
  return readData(
    apiClient.post<ApiResponse<ShiftDraft>>(apiRoutes.shifts.list, body),
    'Draft could not be saved.',
  )
}

export function publishShift(id: number) {
  return readData(
    apiClient.post<ApiResponse<ShiftDraft>>(apiRoutes.shifts.publish(id)),
    'Shift could not be published.',
  )
}

export type EmployerShiftSummary = {
  id: number
  title: string
  categoryName: string
  location: string
  hourlyRateAmount: number
  escrowAmount: number | null
  startsAt: string
  status: string
}

export type ShiftDetail = {
  id: number
  shiftRoleId: number | null
  shiftRoleName: string | null
  customRoleName: string | null
  studentsNeeded: number
  floorStation: string
  startsAt: string
  endsAt: string
  isUrgent: boolean
  hourlyRateId: number
  hourlyRateAmount: number
  radiusKm: number
  escrowAmount: number | null
  status: string
  publishedAt: string | null
  skills: LookupItem[]
}

export type UpdateShiftBody = {
  shiftRoleId: number | null
  customRoleName: string
  studentsNeeded: number
  floorStation: string
  startsAt: string
  endsAt: string
  isUrgent: boolean
  hourlyRateId: number
  skillIds: number[]
  radiusKm: number
}

export function getMyShifts() {
  return readData(
    apiClient.get<ApiResponse<EmployerShiftSummary[]>>(apiRoutes.shifts.list),
    'Shifts could not be loaded.',
  )
}

export function getShift(id: number) {
  return readData(
    apiClient.get<ApiResponse<ShiftDetail>>(apiRoutes.shifts.one(id)),
    'Shift could not be loaded.',
  )
}

export function updateShift(id: number, body: UpdateShiftBody) {
  return readData(
    apiClient.put<ApiResponse<ShiftDetail>>(apiRoutes.shifts.one(id), body),
    'Shift could not be updated.',
  )
}

export type ShiftListItem = {
  id: number
  roleName: string | null
  businessName: string
  hubName: string
  categoryName: string
  floorStation: string
  startsAt: string
  endsAt: string
  isUrgent: boolean
  hourlyRateAmount: number
  radiusKm: number
  escrowAmount: number | null
  skillNames: string
  hasApplied: boolean
}

export type ShiftListResult = {
  totalCount: number
  items: ShiftListItem[]
}

export type ShiftListParams = {
  keyword?: string
  hubId?: number
  businessCategoryId?: number
  minRate?: number
  maxRate?: number
  window?: string
  page: number
  pageSize: number
}

export function getShiftList(params: ShiftListParams) {
  return readData(
    apiClient.get<ApiResponse<ShiftListResult>>(apiRoutes.shiftList, { params }),
    'Shifts could not be loaded.',
  )
}