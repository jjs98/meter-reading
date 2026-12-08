export type CreateReadingEndpointRequest = {
    meterId?: number;
    number: string;
    readingDate: string;
    feedInNumber?: (string) | (null);
  };
