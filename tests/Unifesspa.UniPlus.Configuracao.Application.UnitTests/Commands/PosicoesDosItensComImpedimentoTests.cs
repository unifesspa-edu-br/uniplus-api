namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class PosicoesDosItensComImpedimentoTests
{
    [Fact]
    public async Task Criar_ItemNaoLidoAntesDeItemRecusado_ConservaAsPosicoes()
    {
        CenarioDoHandlerDoModelo cenario = new();
        ImpedimentoInput impedimento = new(Quando("CERTIFICADO", true), "Mensagem");
        DadoColetadoInput primeiro = Montar("CERTIFICADO", 0, "INVALIDO").ComImpedimento(impedimento).Construir();
        DadoColetadoInput segundo = Montar("CERTIFICADO", 1).ComRotulo("Texto\0").NaSecao("AUSENTE").ComImpedimento(impedimento).Construir();
        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(primeiro, segundo));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("conteudo.itens[1].apresentacao.rotulo", ModeloFormularioErrorCodes.TextoNaoGravavel),
            ("conteudo.itens[0].regras.impedimento", ItemFormularioErrorCodes.ImpedimentoForaDaInscricao),
            ("conteudo.itens[1].regras.impedimento", ItemFormularioErrorCodes.ImpedimentoForaDaInscricao),
            ("conteudo.itens[1].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
        await cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }
}
