namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>O filtro por situação da lista de julgamentos aceita só os códigos publicados.</summary>
public sealed class FiltroPedidoDeJulgamentosTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("AGUARDANDO_FIM_DO_PRAZO", SituacaoDoJulgamento.AguardandoFimDoPrazo)]
    [InlineData("PRONTO_PARA_JULGAR", SituacaoDoJulgamento.ProntoParaJulgar)]
    [InlineData("DECIDIDO", SituacaoDoJulgamento.Decidido)]
    public void CodigoPublicado_EAusencia_SaoAceitos(string? codigo, SituacaoDoJulgamento? esperada)
    {
        Result<SituacaoDoJulgamento?> filtro = FiltroPedidoDeJulgamentos.Resolver(codigo);

        (filtro.IsSuccess, filtro.Value).Should().Be((true, esperada));
    }

    [Fact]
    public void CodigoDesconhecido_RecusaNoCampoSituacao()
    {
        FieldError recusa = FiltroPedidoDeJulgamentos.Resolver("ENCERRADO").Errors.Should().ContainSingle().Subject;

        (recusa.Field, recusa.Error.Code).Should().Be(("situacao", JulgamentoDeRecursoErrorCodes.FiltroDeSituacaoInvalido));
    }
}
