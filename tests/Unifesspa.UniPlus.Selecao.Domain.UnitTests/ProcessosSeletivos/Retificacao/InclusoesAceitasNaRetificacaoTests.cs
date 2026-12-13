namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class InclusoesAceitasNaRetificacaoTests
{
    [Theory]
    [InlineData("/cronograma/fases")]
    [InlineData("/etapas")]
    public void Conferir_ParteIncluidaESeuConteudo_Aceita(string bloco)
    {
        AlteracoesDoDocumento alteracoes = new([
            new(bloco, "nova", null, bloco + "/1", TipoDaAlteracao.ParteIncluida),
            new(bloco, "nova", "nome", bloco + "/1/nome", TipoDaAlteracao.CampoAlterado)]);
        alteracoes.IncluemPartes.Should().BeTrue();
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes).Should().BeEmpty();
    }

    [Theory]
    [InlineData("/cronograma/fases", "tipoFaseCodigo")]
    [InlineData("/cadastroDeReserva", "numeroDaChamada")]
    [InlineData("/formularios", "titulo")]
    public void Conferir_CampoNaoAceito_RecusaComMensagemAtual(string bloco, string campo)
    {
        AlteracoesDoDocumento alteracoes = new([new(bloco, "existente", campo, bloco + "/0/" + campo, TipoDaAlteracao.CampoAlterado)]);
        FieldError recusa = AlteracoesAceitasNaRetificacao.Conferir(alteracoes).Should().ContainSingle().Subject;
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        recusa.Error.Message.Should().Contain("inclusão de novas fases e etapas ao fim");
        alteracoes.IncluemPartes.Should().BeFalse();
    }

    [Theory]
    [InlineData(TipoDaAlteracao.ParteRetirada)]
    [InlineData(TipoDaAlteracao.OrdemAlterada)]
    public void Conferir_RetiradaOuReordenacao_Recusa(TipoDaAlteracao tipo)
    {
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", null, null, "/cronograma/fases", tipo)]);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes).Should().ContainSingle();
    }
}
