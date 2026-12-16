namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class RetiradaAceitaNaRetificacaoTests
{
    [Theory]
    [InlineData("/cronograma/fases", "bancasRequeridas")]
    [InlineData("/etapas", "bancas")]
    public void Conferir_RetiradaDeBanca_AceitaForma(string bloco, string campo)
    {
        AlteracoesDoDocumento alteracoes = new([new(bloco, "lugar", campo, "/lista", TipoDaAlteracao.ParteRetirada)]);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes).Should().BeEmpty();
    }

    [Theory]
    [InlineData("/cronograma/fases")]
    [InlineData("/etapas")]
    public void Conferir_RetiradaDeFaseOuEtapa_RecusaForma(string bloco)
    {
        AlteracoesDoDocumento alteracoes = new([new(bloco, "lugar", null, "/parte", TipoDaAlteracao.ParteRetirada)]);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes).Should().ContainSingle()
            .Which.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }
}
