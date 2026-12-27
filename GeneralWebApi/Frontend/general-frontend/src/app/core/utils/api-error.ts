/**
 * An answer of the API that refused the request, for callers that treat some statuses differently
 */
export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number
  ) {
    super(message);
  }
}
