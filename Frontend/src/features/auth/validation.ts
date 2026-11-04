export type FieldError = {
    email? : string,
    phone? : string,
    password? : string,
    fullName?:string,
    college?:string,
    course?:string,
    semester?:string,
    businessName?:string,
    category?:string,
    hub?:string,
    pan?:string,
    ownerName?:string,
    confirmPassword?:string,
    acceptedTerms?:string,
}

export function validateRegister(email:string,
    phone:string,
    password:string,
    role :'student'|'employer',
    fullName :string,
    collegeId:number,
    courseId:number,
    semesterId:number,
    businessName:string,
    businessCategoryId:number,
    hubId:number,
    panNumber:string,
    ownerName:string,
    confirmPassword:string,
    acceptedTerms:boolean,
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

    if(role === 'employer')
    {
        if(!businessName.trim()) errors.businessName = 'Business name is required.'
        if(!businessCategoryId) errors.category = 'Select a category.'
        if(!hubId) errors.hub = 'Select a hub.'
        if(!/^\d{9}$/.test(panNumber.trim())) errors.pan = 'PAN must be 9 digits.'
        if(!ownerName.trim()) errors.ownerName = 'Owner name is required.'
        if(password && password !== confirmPassword) errors.confirmPassword = 'Passwords do not match.'
        if(!acceptedTerms) errors.acceptedTerms = 'Accept the labor terms to register.'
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

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const nepalMobilePattern = /^(98|97)\d{8}$/

export function validateForgotContact(contact: string): string | null {
    const value = contact.trim()
    if (!value) return 'Enter your email or mobile number.'
    if (value.includes('@')) {
        if (!emailPattern.test(value)) return 'Enter a valid email or phone number.'
        return null
    }
    if (!nepalMobilePattern.test(value)) {
        return 'Enter a valid email or phone number.'
    }
    return null
}