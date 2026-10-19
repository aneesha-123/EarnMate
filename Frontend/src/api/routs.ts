export const apiRoutes = {
    auth : {
        login :'/api/v1/auth/login',
        register:'/api/v1/auth/register',
    },
    colleges:'/api/v1/colleges',
    courses:'/api/v1/courses',
    semesters:'/api/v1/semesters',
    students:{
        me:'/api/v1/students/me'
    }
} as const