// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/initials.ts

/**
 * Letters shown in the avatar of a person: Anna Conti -> AC, admin -> AD
 */
export function getInitials(name?: string | null): string {
  const words = (name ?? '').trim().split(/\s+/);
  const letters =
    words.length > 1 ? words[0][0] + words[words.length - 1][0] : words[0];
  return letters.slice(0, 2).toUpperCase();
}
