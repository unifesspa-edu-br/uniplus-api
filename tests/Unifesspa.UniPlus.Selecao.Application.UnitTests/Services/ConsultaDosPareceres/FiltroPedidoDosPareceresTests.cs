namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class FiltroPedidoDosPareceresTests
{
    [Fact(DisplayName = "Os códigos publicados viram o filtro, e o parâmetro vazio não filtra")]
    public void Resolver_CodigosPublicados_Le()
    {
        FiltroPedidoDosPareceres.Resolver("DESFAVORAVEL", "DEIXOU_DE_VALER", "1-0").Value
            .Should().Be(new FiltroDosPareceres(SentidoDoMotivo.Desfavoravel, FiltroPelaSituacaoDoParecer.DeixouDeValer, "1-0"));
        FiltroPedidoDosPareceres.Resolver("", null, "").Value.Should().Be(new FiltroDosPareceres(null, null, null));
    }

    [Fact(DisplayName = "Os dois filtros inválidos são recusados juntos, cada um no campo dele")]
    public void Resolver_CodigosDesconhecidos_RecusaCadaCampo() =>
        FiltroPedidoDosPareceres.Resolver("OUTRO", "OUTRA", null).Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("sentido", ParecerDaClassificacaoErrorCodes.FiltroDeSentidoInvalido), ("situacaoDoParecer", ParecerDaClassificacaoErrorCodes.FiltroDeSituacaoInvalido));
}
