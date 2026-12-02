export interface Reading {
  id?: number;
  meterId: number;
  number: string;
  feedInNumber?: string | null;
  readingDate: string;
}
