import axios from 'axios'

const apiUrl = import.meta.env.VITE_API_BASE_URL;

export const apiClient = axios.create({
    baseURL:apiUrl
})

apiClient.interceptors.request.use((config)=>{
    const token = localStorage.getItem('earnmate_token')
    if(token) config.headers.Authorization = `Bearer ${token}`
    return config
})