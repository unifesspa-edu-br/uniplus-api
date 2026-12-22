namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// A leitura das entradas da classificação pelos serviços da aplicação e o Postgres real, num processo do ENEM publicado, com a
/// versão que as inscrições fixaram lida do que foi congelado.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class LeituraDasEntradasDaClassificacaoTests(CascadingFixture fixture)
{
    private const string OutraEdicao = "2026";
    private static readonly DateOnly Nascimento = new(2001, 2, 3);

    [Fact(DisplayName = "O nascimento e as edições são os da própria inscrição: a resposta de familiar e a de recurso não entram")]
    public async Task LerAsync_IgnoraRespostaDeGrupoEDeRecurso()
    {
        (Publicado publicado, Dictionary<int, Guid> inscricoes) = await PrepararAsync();

        DadosDaInscricaoNoCalculo lida = (await LerAsync(publicado)).Inscricoes.Single(i => i.InscricaoId == inscricoes[0]);

        lida.DataDeNascimento.Should().Be(Nascimento);
        lida.Edicoes.Select(static edicao => edicao.Ano).Should().Equal(2025);
        lida.Opcoes.Should().Be(OpcoesDeCursoDaInscricao.Reidratar(publicado.OfertaTecnologicaId, publicado.OfertaHumanisticaId));
    }

    [Fact(DisplayName = "Quem indicou cada edição é quem a importação das notas do INEP considera daquela edição")]
    public async Task LerAsync_EdicoesIguaisAsDaImportacao()
    {
        (Publicado publicado, _) = await PrepararAsync();
        EntradasDaClassificacao lidas = await LerAsync(publicado);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IInscritosDaEdicaoDoEnem importacao = escopo.ServiceProvider.GetRequiredService<IInscritosDaEdicaoDoEnem>();

        foreach (string edicao in new[] { Edicao, OutraEdicao })
        {
            IReadOnlyList<Guid> daImportacao = await importacao.ListarIdsDasInscricoesAsync(publicado.ProcessoId, edicao);
            lidas.Inscricoes.Where(i => i.Edicoes.Contains(EdicaoDoEnemDaNota.De(edicao))).Select(static i => i.InscricaoId).Should().BeEquivalentTo(daImportacao);
        }
    }

    [Fact(DisplayName = "A faixa etária calculada volta para ser gravada, e a leitura não muda respostas, revisões nem histórico")]
    public async Task LerAsync_NaoGrava()
    {
        (Publicado publicado, Dictionary<int, Guid> inscricoes) = await PrepararAsync();
        Gravado antes = await GravadoAsync(publicado);

        EntradasDaClassificacao lidas = await LerAsync(publicado);

        lidas.CalculadosAGravar.Should().ContainSingle().Which.Should().BeEquivalentTo(new { InscricaoId = inscricoes[0], DadoCodigo = "FAIXA_ETARIA" });
        antes.Respostas.Should().NotBeEmpty();
        (await GravadoAsync(publicado)).Should().BeEquivalentTo(antes, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "Gravar a faixa etária calculada avança a revisão e não muda o resumo das entradas")]
    public async Task LerAsync_FaixaEtariaGravada_MesmoResumo()
    {
        (Publicado publicado, _) = await PrepararAsync();
        EntradasDaClassificacao antes = await LerAsync(publicado);
        IReadOnlyList<int> revisoes = (await GravadoAsync(publicado)).Revisoes;
        await using (AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope())
        {
            (await escopo.ServiceProvider.GetRequiredService<IGravacaoDosDadosCalculados>().GravarAsync(antes.CalculadosAGravar, DateTimeOffset.UtcNow)).Should().BeEmpty();
            await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        }

        EntradasDaClassificacao depois = await LerAsync(publicado);

        depois.CalculadosAGravar.Should().BeEmpty();
        (await GravadoAsync(publicado)).Revisoes.Sum().Should().Be(revisoes.Sum() + 1);
        Resumo(depois).Should().Be(Resumo(antes));
    }

    // As notas não vêm desta leitura: o resumo aqui é só o dos dados da inscrição.
    private static string Resumo(EntradasDaClassificacao lidas) => ResumoDasEntradas.De(Guid.Empty, [.. lidas.Inscricoes.Select(static inscricao =>
        new PessoaNoCalculo(inscricao, new[] { inscricao.Opcoes.Primeira, inscricao.Opcoes.Segunda }.OfType<Guid>()
            .ToDictionary(static oferta => oferta, static _ => (IReadOnlyList<EdicaoDoEnemNaOferta>)[])))]);

    private async Task<(Publicado Publicado, Dictionary<int, Guid> Inscricoes)> PrepararAsync()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture, desempataPorIdoso: true);
        Dictionary<int, Guid> inscricoes = await ImportacaoDeNotasDeTeste.InscreverAsync(fixture, publicado, [0, 1], semSegundaOpcao: [1]);
        await ResponderAsync(inscricoes[0]);
        return (publicado, inscricoes);
    }

    // O nascimento da própria pessoa e, para a leitura ignorar, o nascimento e a edição de um familiar e os de um recurso.
    private async Task ResponderAsync(Guid inscricao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao).Select(static p => p.Id).SingleAsync();
        OcorrenciaDeGrupoDaInscricaoRecord familiar = Familiar(preenchimento, inscricao);
        db.OcorrenciasDeGrupoDaInscricao.Add(familiar);
        await db.SaveChangesAsync();
        db.RespostasDaInscricao.AddRange(
            NascimentoEm(Nascimento, preenchimento, inscricao),
            NascimentoEm(new DateOnly(1970, 1, 1), preenchimento, inscricao, ocorrencia: familiar.Id),
            NascimentoEm(new DateOnly(1980, 1, 1), preenchimento, inscricao, recurso: Guid.CreateVersion7()),
            OutraEdicaoEm(preenchimento, inscricao, ocorrencia: familiar.Id),
            OutraEdicaoEm(preenchimento, inscricao, recurso: Guid.CreateVersion7()));
        await db.SaveChangesAsync();
    }

    private static OcorrenciaDeGrupoDaInscricaoRecord Familiar(Guid preenchimento, Guid inscricao) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        PreenchimentoId = preenchimento,
        GrupoCodigo = "COMPOSICAO_FAMILIAR",
        MembroId = "familiar-1",
    };

    private static RespostaDaInscricaoRecord NascimentoEm(DateOnly data, Guid preenchimento, Guid inscricao, Guid? ocorrencia = null, Guid? recurso = null) =>
        Resposta("DATA_NASCIMENTO", data, null, preenchimento, inscricao, ocorrencia, recurso);

    private static RespostaDaInscricaoRecord OutraEdicaoEm(Guid preenchimento, Guid inscricao, Guid? ocorrencia = null, Guid? recurso = null) =>
        Resposta(EdicoesDoEnem.Dado, null, OutraEdicao, preenchimento, inscricao, ocorrencia, recurso);

    private static RespostaDaInscricaoRecord Resposta(string dado, DateOnly? data, string? codigo, Guid preenchimento, Guid inscricao, Guid? ocorrencia, Guid? recurso) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        PreenchimentoId = preenchimento,
        OcorrenciaId = ocorrencia,
        RecursoId = recurso,
        DadoCodigo = dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = data is null ? TipoDoValorDeResposta.Opcao : TipoDoValorDeResposta.Data,
        ValorData = data,
        ValorCodigo = codigo,
    };

    private async Task<EntradasDaClassificacao> LerAsync(Publicado publicado)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        ConfiguracaoVigente vigente = (await escopo.ServiceProvider.GetRequiredService<ConfiguracaoVigenteDoProcesso>()
            .LerAsync(publicado.ProcessoId, DateTimeOffset.UtcNow, CancellationToken.None)).Value!;
        Result<EntradasDaClassificacao> lidas = await escopo.ServiceProvider.GetRequiredService<LeituraDasEntradasDaClassificacao>()
            .LerAsync(publicado.ProcessoId, ConfiguracaoComCalculoDeTeste.De(vigente), CancellationToken.None);
        lidas.IsSuccess.Should().BeTrue(lidas.Error?.Message);
        return lidas.Value!;
    }

    private async Task<Gravado> GravadoAsync(Publicado publicado)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IQueryable<InscricaoRecord> doProcesso = db.Inscricoes.AsNoTracking().Where(i => i.ProcessoSeletivoId == publicado.ProcessoId);
        return new(
            await doProcesso.OrderBy(static i => i.Id).Select(static i => i.Revisao).ToListAsync(),
            await db.RespostasDaInscricao.AsNoTracking().Where(r => doProcesso.Any(i => i.Id == r.InscricaoId)).OrderBy(static r => r.Id).ToListAsync(),
            await db.Set<HistoricoDaResposta>().AsNoTracking().Where(h => doProcesso.Any(i => i.Id == h.InscricaoId)).OrderBy(static h => h.Id).ToListAsync());
    }

    private sealed record Gravado(IReadOnlyList<int> Revisoes, IReadOnlyList<RespostaDaInscricaoRecord> Respostas, IReadOnlyList<HistoricoDaResposta> Historico);
}
