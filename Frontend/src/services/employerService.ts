import { apiClient } from "../api/client";
import { apiRoutes } from "../api/routs";


type ApiResponse<T> ={
    success : boolean
    message : string
    data : T | null
    error : string[]
}

export type EmployerProfile ={
  businessName: string
  ownerName: string
  email: string | null
  phone: string | null
  businessCategoryId: number
  categoryName: string
  hubId: number
  hubName: string
  panNumber: string
}

export type UpdateEmployerProfile = {
  businessName: string
  ownerName: string
  businessCategoryId: number
  hubId: number
  panNumber: string
  email: string
  phone: string
}

export async function getMyEmployerProfile():Promise<EmployerProfile>{
    const response = await apiClient.get<ApiResponse<EmployerProfile>>(apiRoutes.employer.me)
    if(!response.data.success || !response.data.data)
    {
        throw new Error(response.data.message || 'Profile could not be loaded.')
    }
    return response.data.data
}

export async function updateMyEmployerProfile(profile: UpdateEmployerProfile): Promise<EmployerProfile> {
  const response = await apiClient.put<ApiResponse<EmployerProfile>>(apiRoutes.employer.me, profile, {
    headers: { 'Content-Type': 'application/json' },
  })
  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Profile could not be updated.')
  }
  return response.data.data
}
