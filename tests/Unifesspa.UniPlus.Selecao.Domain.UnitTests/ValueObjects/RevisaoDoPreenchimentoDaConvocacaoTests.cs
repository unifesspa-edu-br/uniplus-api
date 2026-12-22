namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RevisaoDoPreenchimentoDaConvocacaoTests
{
    private static readonly RevisaoDoPreenchimentoDaConvocacao Atual = new(Guid.CreateVersion7(), 3, Guid.CreateVersion7(), "HABILITACAO");

    [Fact(DisplayName = "O ETag traz a inscrição, a revisão, a convocação e o formulário")]
    public void ETag_TrazTodasAsPartes() =>
        Atual.ETag.Should().Be($"\"{Atual.InscricaoId}:3:{Atual.ConvocacaoId}:HABILITACAO\"");

    [Fact(DisplayName = "O ETag atual permite gravar")]
    public void Conferir_ETagAtual_Permite() =>
        Atual.Conferir(PrecondicaoIfMatch.DeTags([Atual.ETag])).Should().BeNull();

    [Fact(DisplayName = "Sem If-Match, a gravação pede para recarregar o formulário")]
    public void Conferir_SemPrecondicao_Exige() =>
        Atual.Conferir(PrecondicaoIfMatch.Ausente)!.Code.Should().Be(InscricaoErrorCodes.PrecondicaoRequerida);

    [Fact(DisplayName = "O ETag de outra revisão, de outra convocação ou de outro formulário não permite gravar")]
    public void Conferir_ETagDeOutroEstado_Recusa()
    {
        RevisaoDoPreenchimentoDaConvocacao[] outros =
        [
            Atual with { Revisao = 2 }, Atual with { ConvocacaoId = Guid.CreateVersion7() },
            Atual with { FormularioCodigo = "PRE_HABILITACAO" }, Atual with { InscricaoId = Guid.CreateVersion7() },
        ];

        outros.Select(static outro => Atual.Conferir(PrecondicaoIfMatch.DeTags([outro.ETag]))?.Code)
            .Should().AllBe(InscricaoErrorCodes.PrecondicaoFalhou);
    }
}
