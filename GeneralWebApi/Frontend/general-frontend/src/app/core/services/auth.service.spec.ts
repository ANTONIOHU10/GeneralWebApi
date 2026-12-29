import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { AuthService } from './auth.service';
import { TokenService } from './token.service';

it('knows who is signed in by the names that the API gives in the token', () => {
  const claims = { nameid: '7', unique_name: 'anna', email: 'a@b.test' };
  TestBed.configureTestingModule({ providers: [provideHttpClient()] });
  TestBed.inject(TokenService).setAccessToken(
    `e30.${btoa(JSON.stringify(claims))}.x`
  );

  expect(TestBed.inject(AuthService).getUserFromToken()).toEqual({
    id: '7',
    username: 'anna',
    email: 'a@b.test',
  });
  sessionStorage.clear();
});
