namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class ImpedimentoEmItemRecusadoTests
{
    [Fact]
    public async Task Handle_TipoInvalidoEImpedimentoForaDaInscricao_DevolveAmbasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        processo.DefinirCronogramaFases([FaseDeIsencao()], [], new([])).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.IsencaoTaxa);
        Mocks mocks = NovosMocks(processo, processo.Id);
        ImpedimentoInput impedimento = new([[Condicao("BAIXA_RENDA", "IGUAL", true)]], "Mensagem");
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0)
            .ComRotulo("Campo").DoTipo("INVALIDO").ComImpedimento(impedimento).Construir();
        Result resultado = await HandleAsync(mocks, new(processo.Id, PapelDoFormularioDeTeste.IsencaoTaxa.Codigo(), [item]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[0].regras.impedimento", ItemFormularioErrorCodes.ImpedimentoForaDaInscricao));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Handle_CondicaoRecusadaEmCampoDeTexto_DevolveTodasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        Mocks mocks = NovosMocks(processo, processo.Id);
        ImpedimentoInput impedimento = new([[Condicao("NOME_SOCIAL", "INVALIDO", "valor")]], "");
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("NOME_SOCIAL", 0)
            .ComRotulo("Campo").DoTipo("TEXTO").ComImpedimento(impedimento).Construir();
        Result resultado = await DefinirNaInscricaoAsync(mocks, processo, [item]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].regras.impedimento.quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.impedimento", ItemFormularioErrorCodes.ImpedimentoNaoCabeNoCampo),
            ("itens[0].regras.impedimento.mensagem", ItemFormularioErrorCodes.ImpedimentoMensagemInvalida));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
    private static FaseCronograma FaseDeIsencao() => FaseCronograma.Criar(ChaveLocal.Criar("isencao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "ISENCAO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: true),
        new DecisoesDeCronogramaDaFase(1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([ProdutoDaFase.Criar("ISENCAO", PapelDaPublicacaoPrevista.Definitivo)], null), []).Value!;
}
