import { Link } from 'react-router-dom'

export function AuthHeader() {
  return (
    <header className="sticky top-0 z-40 bg-surface/90 px-6 py-4 backdrop-blur-md lg:px-10">
      <div className="mx-auto flex max-w-7xl items-center">
        <Link to="/login" className="flex items-center gap-2.5">
          <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-[#16324f] text-sm font-extrabold text-white">
            EM
          </span>
          <span className="font-display text-xl font-extrabold tracking-tight text-[#16324f]">
            EarnMate
          </span>
        </Link>
      </div>
    </header>
  )
}
