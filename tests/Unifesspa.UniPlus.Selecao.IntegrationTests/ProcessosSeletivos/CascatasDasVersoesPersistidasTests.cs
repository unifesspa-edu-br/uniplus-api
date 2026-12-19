namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class CascatasDasVersoesPersistidasTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Persistir_PreenchimentosDistintos_ConservaAberturaELigaOsAtos()
    {
        (VersaoConfiguracao abertura, VersaoConfiguracao sucessora) = await PersistirVersoesAsync(13);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        VersaoConfiguracao primeira = await db.VersoesConfiguracao.AsNoTracking().SingleAsync(v => v.Id == abertura.Id);
        VersaoConfiguracao segunda = await db.VersoesConfiguracao.AsNoTracking().SingleAsync(v => v.Id == sucessora.Id);
        primeira.HashConfiguracao.Should().Be(abertura.HashConfiguracao);
        primeira.ConfiguracaoCongeladaCanonica.Should().Equal(abertura.ConfiguracaoCongeladaCanonica);
        segunda.NumeroVersao.Should().Be(2);
        segunda.AtoCriadorRetificaId.Should().Be(abertura.AtoCriadorId);
        ConferirPreenchimentos(primeira, segunda);
        segunda.ConfiguracaoCongeladaCanonica.Should().Equal(sucessora.ConfiguracaoCongeladaCanonica);
    }

    [Fact]
    public async Task ObterVersaoVigente_PreenchimentosDistintos_SelecionaPeloInstante()
    {
        (VersaoConfiguracao abertura, VersaoConfiguracao sucessora) = await PersistirVersoesAsync(14);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivoRepository repository = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        (await repository.ObterVersaoVigenteAsync(abertura.ProcessoSeletivoId, Inicio.AddTicks(-10), CancellationToken.None)).Should().BeNull();
        VersaoConfiguracao? primeira = await repository.ObterVersaoVigenteAsync(abertura.ProcessoSeletivoId, Inicio, CancellationToken.None);
        primeira!.Id.Should().Be(abertura.Id);
        VersaoConfiguracao? segunda = await repository.ObterVersaoVigenteAsync(abertura.ProcessoSeletivoId, Inicio.AddDays(2), CancellationToken.None);
        segunda!.Id.Should().Be(sucessora.Id);
        ConferirPreenchimentos(primeira, segunda);
    }

    private async Task<(VersaoConfiguracao Abertura, VersaoConfiguracao Sucessora)> PersistirVersoesAsync(int variante)
    {
        ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico(variante);
        PreenchimentoDeclarado preenchimento = PreenchimentoFederalDeTeste.Criar();
        processo.DefinirPreenchimentoDasVagas(preenchimento).IsSuccess.Should().BeTrue();
        VersaoConfiguracao abertura = VersaoConfiguracao.Abrir(processo.Id, Congelar(processo), Guid.CreateVersion7(), "teste", Inicio);
        processo.DefinirPreenchimentoDasVagas(preenchimento with { Linhas = preenchimento.Linhas!.Reverse().ToArray() }).IsSuccess.Should().BeTrue();
        VersaoConfiguracao sucessora = VersaoConfiguracao.Suceder(abertura,
            Congelar(processo, new RetificacaoDoEdital(abertura.AtoCriadorId, "Corrige a ordem das linhas de remanejamento", [])), Guid.CreateVersion7(), "teste", Inicio.AddDays(1));
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.Add(processo);
        db.AddRange(abertura, sucessora);
        await db.SaveChangesAsync();
        return (abertura, sucessora);
    }

    private static DocumentoCongelado Congelar(ProcessoSeletivo processo, RetificacaoDoEdital? retificacao = null)
    {
        Unifesspa.UniPlus.Selecao.Application.Abstractions.SnapshotCanonico snapshot = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo, retificacao));
        return new DocumentoCongelado(snapshot.Bytes, snapshot.SchemaVersion, snapshot.AlgoritmoHash, ExemploDeProcessoSeletivo.HashDocumento);
    }

    private static void ConferirPreenchimentos(VersaoConfiguracao abertura, VersaoConfiguracao sucessora)
    {
        JsonArray primeiras = LinhasDoPreenchimento(abertura);
        JsonArray segundas = LinhasDoPreenchimento(sucessora);
        primeiras.Count.Should().BeGreaterThan(1);
        segundas.Count.Should().Be(primeiras.Count);
        JsonNode.DeepEquals(primeiras, segundas).Should().BeFalse();
        for (int indice = 0; indice < primeiras.Count; indice++)
            JsonNode.DeepEquals(primeiras[indice], segundas[segundas.Count - indice - 1]).Should().BeTrue();
    }

    private static JsonArray LinhasDoPreenchimento(VersaoConfiguracao versao) =>
        JsonNode.Parse(versao.ConfiguracaoCongelada)!["preenchimentoDasVagas"]!["quadroDeRemanejamento"]!.AsArray();
}
