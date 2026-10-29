export const apiRoutes = {
    auth : {
        login :'/api/v1/auth/login',
        register:'/api/v1/auth/register',
        refresh:'/api/v1/auth/refresh',
        logout:'/api/v1/auth/logout',
    },
    colleges:'/api/v1/colleges',
    courses:'/api/v1/courses',
    semesters:'/api/v1/semesters',
    businessCategories:'/api/v1/business-categories',
    hubs:'/api/v1/hubs',
    students:{
        me:'/api/v1/students/me'
    },
    employer:{
        me:'/api/v1/employer/me'
    },
    shifts: {
    list: '/api/v1/shifts',
    one: (id: number) => `/api/v1/shifts/${id}`,
    publish: (id: number) => `/api/v1/shifts/${id}/publish`,
    },
    shiftRoles: '/api/v1/shift-roles',
    skills: '/api/v1/skills',
    hourlyRates: '/api/v1/hourly-rates'
} as const