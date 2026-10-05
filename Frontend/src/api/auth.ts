import { isAxiosError } from "axios";
import { apiClient } from "./client";

export type RoleMode =  1 | 2


export async function login(email:string,password:string)
{
    const response = await apiClient.post<{userId: number}>(
        '/api/v1/auth/login',
        {
            email,
            password,
        }
    )
    return response.data;
}

export async function register(
    email:string,
    phoneE164: string | null,
    password : string,
    roleMode : RoleMode,

){
    const response = await apiClient.post<{userId:number}>
    (
        '/api/v1/auth/register',
        {
            email,
            phoneE164,
            password,
            roleMode
        }
    )
    return response.data;
}
    
export function readApiError(error:unknown)
{
    if(!isAxiosError(error) )return 'Request failes'

    const data = error.response?.data
    if(typeof data === 'string') return data
    if(Array.isArray(data)) return data.join('')
    if(data && typeof data === 'object' && 'message' in data)
    {
        return String((data as {message: string}).message)
    }
    return 'Request failed.'
}