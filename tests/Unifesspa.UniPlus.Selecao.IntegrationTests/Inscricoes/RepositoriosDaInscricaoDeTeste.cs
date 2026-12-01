namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

internal static class RepositoriosDaInscricaoDeTeste
{
    public static InscricaoRepository Inscricoes(UniPlusDbContext db, InscricaoDbFixture fixture, IUniPlusEncryptionService? encryption = null, TimeProvider? relogio = null) =>
        new(db, encryption ?? fixture.Encryption, new CalculadorDoIndiceCegoDoCpf(fixture.BlindIndex),
            relogio ?? new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), Comprovantes(db, fixture, encryption), new DocumentoDaInscricaoRepository(db));

    public static ComprovanteDaInscricaoRepository Comprovantes(UniPlusDbContext db, InscricaoDbFixture fixture, IUniPlusEncryptionService? encryption = null) =>
        new(db, encryption ?? fixture.Encryption, fixture.BlindIndex);
}
