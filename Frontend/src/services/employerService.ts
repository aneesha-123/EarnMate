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
  categoryName: string
  hubName: string
  panNumber: string
}

export async function getMyEmployerProfile():Promise<EmployerProfile>{
    const response = await apiClient.get<ApiResponse<EmployerProfile>>(apiRoutes.employer.me)
    if(!response.data.success || !response.data.data)
    {
        throw new Error(response.data.message || 'Profile could not be loaded.')
    }
    return response.data.data
}
