// https://docs.cypress.io/api/introduction/api.html
describe('My First Test', () => {
  beforeEach(() => {
    // Stub every Supabase REST call so the spec does not need a live backend.
    cy.intercept('GET', '**/rest/v1/**', { statusCode: 200, body: [] })
  })

  it('Visits the app root url', () => {
    cy.visit('/')
    cy.contains('strong', 'Bervianto Leo Pratama')
  })
})
