namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Runtime.CompilerServices;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

internal static class RepositoriosDaInscricaoDeTeste
{
    private static readonly ConditionalWeakTable<UniPlusDbContext, RespostasCifradasLidas> Memorias = new();

    public static InscricaoRepository Inscricoes(UniPlusDbContext db, InscricaoDbFixture fixture, IUniPlusEncryptionService? encryption = null, TimeProvider? relogio = null, RespostasCifradasLidas? cifrasLidas = null)
    {
        ValorGravadoDaResposta valores = new(encryption ?? fixture.Encryption, cifrasLidas ?? CifrasLidasDoEscopo(db));
        return new(db, new CalculadorDoIndiceCegoDoCpf(fixture.BlindIndex),
            relogio ?? new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), Comprovantes(db, fixture, encryption), new DocumentoDaInscricaoRepository(db),
            valores, new HistoricoDasRespostasNoEnvio(new HistoricoDaInscricaoRepository(db), valores));
    }

    public static ConsultasDaInscricaoDoDono Consultas(UniPlusDbContext db, InscricaoDbFixture fixture, IUniPlusEncryptionService? encryption = null, RespostasCifradasLidas? cifrasLidas = null) =>
        new(db, new CalculadorDoIndiceCegoDoCpf(fixture.BlindIndex), new ValorGravadoDaResposta(encryption ?? fixture.Encryption, cifrasLidas ?? CifrasLidasDoEscopo(db)));

    /// <summary>Lê e grava os valores sem compartilhar as cifras lidas com nenhum repositório.</summary>
    public static ValorGravadoDaResposta Valores(InscricaoDbFixture fixture) => new(fixture.Encryption, new RespostasCifradasLidas());

    private static RespostasCifradasLidas CifrasLidasDoEscopo(UniPlusDbContext db) => Memorias.GetValue(db, static _ => new());

    public static ComprovanteDaInscricaoRepository Comprovantes(UniPlusDbContext db, InscricaoDbFixture fixture, IUniPlusEncryptionService? encryption = null) =>
        new(db, encryption ?? fixture.Encryption, fixture.BlindIndex);
}
