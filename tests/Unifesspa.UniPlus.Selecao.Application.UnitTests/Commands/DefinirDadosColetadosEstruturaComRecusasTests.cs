namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class DefinirDadosColetadosEstruturaComRecusasTests
{
    private static DadoColetadoInput Item(string codigo, int ordem) =>
        EntradaDoDadoColetadoDeTeste.Coletando(codigo, ordem).ComRotulo("Campo").Construir();

    private static Task<Result> Gravar(ProcessoSeletivo processo, IReadOnlyList<DadoColetadoInput>? itens, IReadOnlyList<GrupoColetadoInput>? grupos = null) =>
        HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), itens, grupos));

    private static FaseCronograma FaseDeIsencao() => FaseCronograma.Criar(ChaveLocal.Criar("isencao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "ISENCAO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: true),
        new DecisoesDeCronogramaDaFase(1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([ProdutoDaFase.Criar("ISENCAO", PapelDaPublicacaoPrevista.Definitivo)], null), []).Value!;

    private static async Task<ProcessoSeletivo> ProcessoComDadoEmOutroFormulario()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        processo.DefinirCronogramaFases([FaseDeIsencao()], [], new([])).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.IsencaoTaxa);
        (await Gravar(processo, [Item("BAIXA_RENDA", 0)])).IsSuccess.Should().BeTrue();
        return processo;
    }

    [Fact]
    public async Task Handle_ErroDeLeituraEProblemasEstruturais_AcumulaNaOrdem()
    {
        ProcessoSeletivo processo = await ProcessoComDadoEmOutroFormulario();
        ImpedimentoInput impedimento = new([[Condicao("BAIXA_RENDA", "IGUAL", true)]], "Não permitido");
        DadoColetadoInput invalido = Item("COR_RACA", 0) with { Apresentacao = Item("COR_RACA", 0).Apresentacao! with { TipoDeCampo = "INVALIDO" } };
        DadoColetadoInput outro = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Renda").ComImpedimento(impedimento).Construir() with { PaginaCodigo = "INEXISTENTE" };
        DadoColetadoInput citacao = EntradaDoDadoColetadoDeTeste.Coletando("NOME_SOCIAL", 1).ComRotulo("Nome").DoTipo("TEXTO")
            .ExibidoQuando([[Condicao("FAIXA_DE_RENDA", "IGUAL", "DE_18_A_59")]]).Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.IsencaoTaxa.Codigo(), [invalido, outro, citacao]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[1].regras.impedimento", ItemFormularioErrorCodes.ImpedimentoForaDaInscricao),
            (null, GrafoFormularioErrorCodes.OrdemDuplicada),
            ("itens[2].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido),
            ("itens[1].dadoCodigo", DadoColetadoErrorCodes.DadoDuplicado),
            ("itens[1].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
    }

    [Fact]
    public async Task Handle_CodigoForaDoFormatoENaSecaoInexistente_NaoRepeteCodigoNasMensagens()
    {
        ProcessoSeletivo processo = await ProcessoComDadoEmOutroFormulario();
        const string codigo = "codigo inseguro!";
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.IsencaoTaxa.Codigo(),
            [Item(codigo, 0) with { PaginaCodigo = "INEXISTENTE" }, Item("BAIXA_RENDA", 0)]));
        resultado.IsSuccess.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(e => !e.Error.Message.Contains(codigo, StringComparison.Ordinal));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido),
            (null, GrafoFormularioErrorCodes.OrdemDuplicada),
            ("itens[1].dadoCodigo", DadoColetadoErrorCodes.DadoDuplicado),
            ("itens[0].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
    }

    [Fact]
    public async Task Handle_ItensAusentesEGrupoRecusado_NaoCriaRecusaEstrutural()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await Gravar(processo, null, [Composicao() with { Ordem = null }]);
        resultado.Errors.Select(static e => e.Error.Code).Should().NotContain(GrafoFormularioErrorCodes.OrdemDuplicada);
        resultado.Errors.Should().NotContain(e => e.Error.Code == EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }
    [Fact]
    public async Task Handle_ItemSemOrdemESecaoInexistente_RecusaSecaoNaPosicaoEnviada()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await Gravar(processo, [Item("COR_RACA", 0) with { Ordem = null, PaginaCodigo = "INEXISTENTE" }]);
        resultado.Errors.Should().Contain(e => e.Field == "itens[0].paginaCodigo" && e.Error.Code == EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }

    [Fact]
    public async Task Handle_ItemAceitoComSecaoInexistente_RecusaSecaoNaPosicaoEnviada()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await Gravar(processo, [Item("COR_RACA", 0) with { PaginaCodigo = "INEXISTENTE" }]);
        resultado.Errors.Should().ContainSingle(e => e.Field == "itens[0].paginaCodigo" && e.Error.Code == EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }

    [Fact]
    public async Task Handle_DoisItensSemOrdem_NaoRecusaOrdemRepetida()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await Gravar(processo, [Item("COR_RACA", 0) with { Ordem = null }, Item("BAIXA_RENDA", 0) with { Ordem = null }]);
        resultado.Errors.Should().NotContain(e => e.Error.Code == GrafoFormularioErrorCodes.OrdemDuplicada
            || e.Error.Code == EstruturaFormularioErrorCodes.ItemForaDaOrdemDasSecoes);
    }

    [Fact]
    public async Task Handle_DuasOrdensRepetidas_RecusaCadaOrdem()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await Gravar(processo, [Item("COR_RACA", 0), Item("BAIXA_RENDA", 0), Item("NOME_SOCIAL", 1), Item("NOME", 1)]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio),
            ("itens[2].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio),
            ("itens[3].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio),
            (null, GrafoFormularioErrorCodes.OrdemDuplicada), (null, GrafoFormularioErrorCodes.OrdemDuplicada));
    }

}
