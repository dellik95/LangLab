import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import { HttpStatus } from '../constants/app.constants';
import { API_BASE_URL } from './api-config';
import { ApiError, ApiErrorKind } from './api-error.model';
import { problemDetailsErrorInterceptor } from './api-interceptors';
import { HealthApiService } from './health-api.service';

describe('HealthApiService', () => {
  it('uses configured API_BASE_URL without changing components', async () => {
    const customBaseUrl = 'https://staging-api.langlab.eu';
    TestBed.configureTestingModule({
      providers: [
        { provide: API_BASE_URL, useValue: customBaseUrl },
        provideHttpClient(withInterceptors([problemDetailsErrorInterceptor])),
        provideHttpClientTesting(),
      ],
    });

    const service = TestBed.inject(HealthApiService);
    const httpTesting = TestBed.inject(HttpTestingController);

    const promise = firstValueFrom(service.getLiveness());
    const req = httpTesting.expectOne(`${customBaseUrl}${API_ROUTES.healthLive}`);
    req.flush({ status: 'Healthy' });

    const response = await promise;
    expect(response.status).toBe('Healthy');
    httpTesting.verify();
  });

  it('normalizes network failures into typed ApiError', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsErrorInterceptor])),
        provideHttpClientTesting(),
      ],
    });

    const service = TestBed.inject(HealthApiService);
    const httpTesting = TestBed.inject(HttpTestingController);

    const promise = firstValueFrom(service.getReadiness());
    const req = httpTesting.expectOne(API_ROUTES.healthReady);
    req.error(new ProgressEvent('error'), { status: HttpStatus.NetworkError });

    await expect(promise).rejects.toMatchObject<Partial<ApiError>>({
      kind: ApiErrorKind.Network,
      status: HttpStatus.NetworkError,
    });
    httpTesting.verify();
  });
});
