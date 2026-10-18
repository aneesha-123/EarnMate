export type FieldError = {
    email? : string,
    phone? : string,
    password? : string,
    fullName?:string,
    college?:string,
    course?:string,
    semester?:string,
}

export function validateRegister(email:string,
    phone:string,
    password:string,
    role :'student'|'employer',
    fullName :string,
    collegeId:number,
    courseId:number,
    semesterId:number,
) : FieldError
{
    const errors : FieldError={}

    if(!email.trim() && !phone.trim())
    {
        errors.email  = 'Email or Phone is required.'
    }

    if(email.trim() && !email.includes('@'))
    {
        errors.email ='Enter valid email'
    }

    if(!password)
    {
        errors.password ='Password is required.'
    }else if(password.length < 8)
    {
        errors.password = 'Password must be at least 8 characters.'
    }

    if(role === 'student')
    {
        if(!fullName.trim()) errors.fullName = 'Full name is required.'
        if(!collegeId) errors.college ='Select a college.'
        if(!courseId) errors.course ='Select a course.'
        if(!semesterId) errors.semester = 'Select a semester.'

    }

    return errors

}

export function validateLogin(
    email:string,
    password:string
):FieldError
{
    const errors : FieldError = {}
    if(!email.trim())
    {
        errors.email ='email or Phone is required.'
    }
    return errors
}