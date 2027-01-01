namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class DataDeReferenciaDaHomologacaoNaPublicacaoTests(CascadingFixture fixture)
{
    private static readonly DateOnly DataDaReferencia = new(2026, 1, 31);
    private static readonly DateTimeOffset Instante = new(2026, 11, 2, 9, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "A publicação grava a data de referência do dado citado só no enquadramento da homologação")]
    public async Task Publicar_EnquadramentoPorFaixaEtariaCitadoSoNaHomologacao_GravaADataNaVersao()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(
            fixture, await OpcoesAsync(), Instante);
        VersaoConfiguracao versao = (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId)).Single();

        IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas = await DatasDaVersaoAsync(cenario.Servicos, versao);

        datas.Should().ContainSingle().Which.Should().Be(new DatasDeReferenciaDosDados.DataDoDado("FAIXA_ETARIA", DataDaReferencia, null));
    }

    private async Task<OpcoesDoProcessoSeletivoPublicavel> OpcoesAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OpcoesDoProcessoSeletivoPublicavel opcoes = await ProcessoDoEnemPublicadoDeTeste.ComNotaDoEnemAsync(banco,
            new() { Nome = $"Referência temporal na homologação {Guid.NewGuid():N}", ComBancaDeImportacaoDasNotas = true, ImportacaoDoInepJaEncerrada = true, EdicaoDoExameDaRegraDeHomologacao = 2025 });
        Action<ProcessoSeletivo> configurarEnem = opcoes.Complementar!;
        return opcoes with { Complementar = processo => { configurarEnem(processo); DefinirEnquadramentoNaHomologacao(processo); } };
    }

    private static void DefinirEnquadramentoNaHomologacao(ProcessoSeletivo processo)
    {
        FaseCronograma original = processo.CronogramaFases.Single(static fase => fase.RegraDeHomologacao is not null);
        FaseCronograma[] fases = [.. processo.CronogramaFases.Select(fase => fase.Id == original.Id ? CopiarComRegra(fase, RegraComFaixaEtaria(fase.RegraDeHomologacao!.ResultadoAtoCodigo)) : fase)];
        Result resultado = processo.DefinirCronogramaFases(fases, [], new([]));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, DataDaReferencia, null).Value!).IsSuccess.Should().BeTrue();
    }

    private static RegraDeHomologacaoDasInscricoes RegraComFaixaEtaria(string? resultado)
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("FAIXA_ETARIA", Operador.MaiorIgual, JsonSerializer.SerializeToElement(60)).Value!;
        PredicadoDnf enquadramento = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        CondicaoDeHomologacao homologacao = CondicaoDeHomologacao.Declarar(
            HomologacaoDasInscricoesDeTeste.CodigoDaConfirmacaoDoInep, 2026, HomologacaoDasInscricoesDeTeste.MotivoSemResultadoNoInep, enquadramento).Value!;
        return RegraDeHomologacaoDasInscricoes.Declarar(resultado, [HomologacaoDasInscricoesDeTeste.Alternativa(homologacao)]);
    }

    private static FaseCronograma CopiarComRegra(FaseCronograma fase, RegraDeHomologacaoDasInscricoes regra)
    {
        OrigemDoTipoDeFase origem = new(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
            fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas)
        { Nome = fase.TipoFaseNome };
        DecisoesDeCronogramaDaFase cronograma = new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel)
        { NoMesmoMomentoDaAnterior = fase.NoMesmoMomentoDaAnterior, ReferenciaTemporalDosDados = fase.ReferenciaTemporalDosDados, EtapaDePreAnaliseChave = fase.EtapaDePreAnaliseChave };
        PublicacoesDaFase publicacoes = new([.. fase.Produtos], fase.RegraRecurso, [.. fase.TiposDeDecisao.Select(static tipo => tipo.Codigo())], regra);
        return FaseCronograma.Reidratar(fase.Chave, fase.Id, origem, cronograma, publicacoes, [.. fase.BancasRequeridas]);
    }

    private static async Task<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> DatasDaVersaoAsync(IServiceProvider servicos, VersaoConfiguracao versao)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        Result<EnvelopeReidratado> reidratada = escopo.ServiceProvider.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(versao);
        reidratada.IsSuccess.Should().BeTrue(reidratada.Error?.Message);
        return reidratada.Value!.Configuracao.DatasDeReferenciaDosDados;
    }
}
