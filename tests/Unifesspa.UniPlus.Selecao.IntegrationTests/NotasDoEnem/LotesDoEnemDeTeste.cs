namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os lotes de notas do ENEM que os testes de persistência gravam direto pelo repositório.</summary>
internal static class LotesDoEnemDeTeste
{
    public const string Edicao = "2025";

    public static readonly string Hash = new('a', 64);

    /// <summary>O processo, a versão da configuração, a etapa em que o lote é importado e a origem do envio que o precede.</summary>
    public sealed record Escopo(Guid ProcessoId, Guid VersaoId, Guid EtapaId, OrigemDoAtoDaBanca Origem);

    public static async Task<Escopo> NovoEscopoAsync(InscricaoDbFixture fixture)
    {
        await using UniPlusDbContext semente = fixture.CreateDbContext();
        ProcessoSeletivo processo = await InscricoesDoEnemDeTeste.NovoProcessoAsync(semente);
        Guid versao = await InscricoesDoEnemDeTeste.NovaVersaoAsync(fixture, processo.Id);
        OrigemDoAtoDaBanca origem = await OrigemDoEnvioDeTeste.NovaAsync(semente, processo.Id, versao);
        return new Escopo(processo.Id, versao, Guid.CreateVersion7(), origem);
    }

    public static Task<Guid> InscreverAsync(
        InscricaoDbFixture fixture,
        Escopo escopo,
        PersonasDeTeste.PessoaFicticia pessoa,
        SituacaoInscricao situacao = SituacaoInscricao.Enviada,
        string? edicao = Edicao) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture, new(escopo.ProcessoId, pessoa, situacao, edicao));

    public static ResultadoDaAreaNoRetorno[] Areas(decimal nota = 600m, SituacaoDaProvaNoEnem situacao = SituacaoDaProvaNoEnem.Presente) =>
        [.. AreaDoEnem.Todas.Select(a => new ResultadoDaAreaNoRetorno(a, nota, situacao))];

    public static IReadOnlyList<LinhaEmConflito> LinhasEmConflito(params int[] numerosDasLinhas) =>
        [.. numerosDasLinhas.Select(numero => new LinhaEmConflito(numero, $"24{(uint)numero:D10}", Areas()))];

    public static LoteDeNotasDoEnem NovoLote(
        Escopo escopo,
        ResultadoDoCruzamento cruzamento,
        string arquivoHash,
        DateTimeOffset em,
        string leiaute = "INEP_ENEM_RETORNO",
        IReadOnlyList<AvaliacaoApurada>? avaliacoes = null,
        string edicao = Edicao) =>
        LoteDeNotasDoEnem.Registrar(
            new(escopo.ProcessoId, escopo.EtapaId, edicao), new(leiaute, "v1", Hash, arquivoHash), new("conta-admin", null, em),
            cruzamento.ComNota.Count + cruzamento.LinhasSemInscrito.Count + cruzamento.Conflitos.Sum(c => c.NumerosDasLinhas.Count), escopo.VersaoId, cruzamento, new(avaliacoes ?? [], AvaliarLinhas(cruzamento, avaliacoes ?? [])));

    private static AvaliacaoDaLinhaEmConflito[] AvaliarLinhas(
        ResultadoDoCruzamento cruzamento, IReadOnlyList<AvaliacaoApurada> avaliacoes) =>
        [.. cruzamento.Conflitos.SelectMany(conflito => conflito.Linhas.SelectMany(linha =>
            avaliacoes.Where(a => a.InscricaoId == conflito.InscricaoId && a.Situacao == SituacaoDaAvaliacao.EmConflito)
                .Select(a => new AvaliacaoDaLinhaEmConflito(conflito.InscricaoId, linha.NumeroDaLinha,
                    a.OfertaCursoId, a.GrupoAreaEnemCodigo, new MediaPonderada(linha.Areas.Average(static area => area.Nota), 1m)))))];

    public static ResultadoDoCruzamento ComNota(params (Guid Inscricao, string NumeroEnem, decimal Nota)[] inscritos) =>
        new([.. inscritos.Select(i => new InscritoComNota(i.Inscricao, i.NumeroEnem, Areas(i.Nota)))], [], []);

    /// <summary>Grava os lotes um a um, cada um na sua transação, na ordem em que vêm.</summary>
    public static async Task SalvarAsync(InscricaoDbFixture fixture, params LoteDeNotasDoEnem[] lotes)
    {
        foreach (LoteDeNotasDoEnem lote in lotes)
        {
            await using UniPlusDbContext context = fixture.CreateDbContext();
            await new LoteDeNotasDoEnemRepository(context, RepositoriosDaInscricaoDeTeste.Valores(fixture)).AdicionarAsync(lote);
            await context.SaveChangesAsync();
        }
    }
}
