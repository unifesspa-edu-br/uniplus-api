namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

/// <summary>
/// A lista de itens é obrigatória no corpo: a ausente chega ao domínio, é recusada com o código de campo obrigatório e acumula
/// com as demais recusas (ADR-0125). A lista vazia declara nenhum item e os remove.
/// </summary>
public sealed class DefinirDadosColetadosItensObrigatoriosTests
{
    [Fact(DisplayName = "Lista de itens ausente é recusada no campo com o código de campo obrigatório e nada é gravado")]
    public async Task Handle_ItensAusentes_RecusaNoCampoESemGravar()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);

        Result resultado = await HandleAsync(mocks, ComItens(processo, itens: null));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("itens", CodigosDeValidacao.Obrigatorio));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Lista de itens ausente não apaga os itens já gravados do formulário")]
    public async Task Handle_ItensAusentes_MantemOsItensGravados()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        (await DefinirNaHabilitacaoAsync(processo, [ItemDeCorRaca()])).IsSuccess.Should().BeTrue();

        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), ComItens(processo, itens: null));

        resultado.IsFailure.Should().BeTrue();
        processo.DadosColetados.Select(static f => f.DadoCodigo).Should().Equal("COR_RACA");
    }

    [Fact(DisplayName = "Lista de itens vazia declara nenhum item e remove os gravados")]
    public async Task Handle_ItensVazios_RemoveOsItensGravados()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        (await DefinirNaHabilitacaoAsync(processo, [ItemDeCorRaca()])).IsSuccess.Should().BeTrue();

        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), ComItens(processo, itens: []));

        resultado.IsSuccess.Should().BeTrue();
        processo.DadosColetados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Lista de itens ausente e grupo recusado saem juntos, a lista primeiro")]
    public async Task Handle_ItensAusentesEGrupoRecusado_AcumulaNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupoSemRotulo = EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO_FAMILIAR", 1).ComRotulo("")
            .ComOcorrencias(0, 10).ComCampos(EntradaDoDadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA").ComRotulo("Parentesco").DoTipo("ESCOLHA_UNICA").Construir())
            .Construir();

        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), ComItens(processo, itens: null, [grupoSemRotulo]));

        resultado.Errors.Select(static e => e.Field).Should().Equal("itens", "grupos[0].rotulo");
    }

    [Fact(DisplayName = "No formulário de inscrição, a lista de itens ausente não recebe a mescla do conjunto básico nem recusas dela")]
    public async Task Handle_ItensAusentesNaInscricao_RecusaSoALista()
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        DefinirDadosColetadosCommand command = new(processo.Id, PapelDoFormularioDeTeste.Inscricao.Codigo(), Itens: null);

        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), command);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("itens", CodigosDeValidacao.Obrigatorio));
    }

    [Fact]
    public async Task Handle_ItensAusentesEGrupoCitaIntegracao_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            CatalogoDoConjuntoBasico.Com([.. VocabularioSeed().Select(d => d.Codigo == "BAIXA_RENDA"
                ? d with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Integracao) } : d)]));
        GrupoColetadoInput grupo = GrupoComExibicao("BAIXA_RENDA", true);

        Result resultado = await HandleAsync(mocks, ComItens(processo, null, [grupo]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens", CodigosDeValidacao.Obrigatorio), ("grupos[0].regras.exibicao[0][0].dado", "GrafoFormulario.CitaDadoDeIntegracao"));
    }

    [Fact(DisplayName = "O campo do formulário não coleta o vínculo ativo de graduação, que vem do SIGAA")]
    public async Task Handle_CampoColetaDadoDeIntegracao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            CatalogoDoConjuntoBasico.Com([.. VocabularioSeed(), VinculoComAUnifesspaDeTeste.Dado]));
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando(VinculoComAUnifesspaDeTeste.Codigo).ComRotulo("Vínculo").DoTipo("SIM_OU_NAO").Construir();

        Result resultado = await HandleAsync(mocks, ComItens(processo, [item]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(("itens[0].dadoCodigo", "ItemFormulario.DadoNaoColetavel"));
    }

    [Theory]
    [InlineData("BAIXA_RENDA", true)]
    [InlineData("FAIXA_ETARIA", 18)]
    public async Task Handle_ItensAusentesEDadoColetavelOuCalculado_RecusaSoALista(string dado, object valor)
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = GrupoComExibicao(dado, valor);

        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), ComItens(processo, null, [grupo]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("itens", CodigosDeValidacao.Obrigatorio));
    }

    [Fact]
    public async Task Handle_ItensAusentesEGrupoCitaDadoNaoColetavel_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = GrupoComExibicao("RENDA_PER_CAPITA", 100);

        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), ComItens(processo, null, [grupo]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens", CodigosDeValidacao.Obrigatorio), ("grupos[0].regras.exibicao[0][0].dado", "GrafoFormulario.CitaDadoNaoConhecido"));
    }

    [Fact]
    public async Task Handle_ItensAusentesEGrupoCitaDadoDeFasePosterior_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, FasePosterior()], [], new([])).IsSuccess.Should().BeTrue();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            CatalogoDoConjuntoBasico.Com([.. VocabularioSeed().Select(d => d.Codigo == "BAIXA_RENDA"
                ? d with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = "CLASSIFICACAO:BAIXA_RENDA", PontoResolucao = "RESULTADO_FINAL" } : d)]));
        Result resultado = await HandleAsync(mocks, new(processo.Id, PapelDoFormularioDeTeste.Inscricao.Codigo(), null, [GrupoComExibicao("BAIXA_RENDA", true)]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens", CodigosDeValidacao.Obrigatorio), ("grupos[0].regras.exibicao[0][0].dado", "GrafoFormulario.CitaDadoPosterior"));
    }

    [Fact]
    public async Task Handle_ItensAusentesECitacaoIndiretaDeDerivadoEInformado_RecusaSoALista()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        processo.DefinirRegrasDerivacao([Derivacao("INTERMEDIARIO", "BAIXA_RENDA"), Derivacao("DERIVADO", "INTERMEDIARIO")]).IsSuccess.Should().BeTrue();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DadoCandidatoView baseDoCatalogo = VocabularioSeed().Single(static d => d.Codigo == "BAIXA_RENDA");
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. VocabularioSeed(), Derivado(baseDoCatalogo, "INTERMEDIARIO"), Derivado(baseDoCatalogo, "DERIVADO")]));
        Result resultado = await HandleAsync(mocks, ComItens(processo, null, [GrupoComExibicao("DERIVADO", true)]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("itens", CodigosDeValidacao.Obrigatorio));
    }

    private static DadoCandidatoView Derivado(DadoCandidatoView dado, string codigo) =>
        dado with { Codigo = codigo, Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = $"REGRA_DE_CALCULO:{codigo}" };

    private static ConfiguracaoDerivacaoDado Derivacao(string codigo, string dependencia) => ConfiguracaoDerivacaoDado.Criar(codigo,
        [RegraDerivacaoConfigurada.Criar(0, "SIM", [CondicaoRegraDerivacao.Criar(0, dependencia, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!]).Value!;

    [Fact]
    public async Task Handle_ItensAusentesEGrupoCitaCampoPosterior_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput primeiro = EntradaDoDadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA", 0).ComRotulo("Parentesco")
            .DoTipo("ESCOLHA_UNICA").ExibidoQuando([[Condicao("MENOR_SOB_GUARDA", "IGUAL", true)]]).Construir();
        DadoColetadoInput segundo = EntradaDoDadoColetadoDeTeste.Coletando("MENOR_SOB_GUARDA", 1).ComRotulo("Menor").DoTipo("SIM_OU_NAO").Construir();
        GrupoColetadoInput grupo = GrupoComExibicao("BAIXA_RENDA", true) with { Subitens = [primeiro, segundo] };

        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), ComItens(processo, null, [grupo]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens", CodigosDeValidacao.Obrigatorio), ("grupos[0].subitens[0].regras.exibicao[0][0].dado", "GrafoFormulario.CitaDadoPosterior"));
    }

    private static GrupoColetadoInput GrupoComExibicao(string dado, object valor)
    {
        GrupoColetadoInput grupo = EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO_FAMILIAR", 1).ComRotulo("Família")
            .ComOcorrencias(0, 10).ComCampos(EntradaDoDadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA").ComRotulo("Parentesco").DoTipo("ESCOLHA_UNICA").Construir()).Construir();
        return grupo with { Regras = grupo.Regras! with { Exibicao = [[Condicao(dado, "IGUAL", valor)]] } };
    }

    private static FaseCronograma FasePosterior() => FaseCronograma.Criar(ChaveLocal.Criar("resultado").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: new DateTimeOffset(2026, 4, 1, 12, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 4, 20, 12, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;

    private static DadoColetadoInput ItemDeCorRaca() =>
        EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").ComRotulo("Cor ou raça").DoTipo("ESCOLHA_UNICA").ComObrigatoriedade("NUNCA").Construir();

    private static DefinirDadosColetadosCommand ComItens(
        ProcessoSeletivo processo, IReadOnlyList<DadoColetadoInput>? itens, IReadOnlyList<GrupoColetadoInput>? grupos = null) =>
        new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), itens, grupos);
}
