namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class MotivosDaRetificacaoTests
{
    private static readonly AlteracoesDoDocumento PartesNovas = new([
        new("/cronograma/fases", "nova", null, "/cronograma/fases/0", TipoDaAlteracao.ParteIncluida),
        new("/etapas", "nova-etapa", null, "/etapas/0", TipoDaAlteracao.ParteIncluida)]);

    [Fact]
    public void Conferir_InclusoesEReordenacao_AceitaPorIdentidade()
    {
        MotivoNoDocumento primeiro = Motivo(0, "existente", "A", "texto");
        MotivoNoDocumento segundo = Motivo(1, "existente", "B", null);
        MotivoNoDocumento novo = Motivo(0, "nova", "C", null);
        MotivosDaRetificacao.Conferir([primeiro, segundo], [novo, segundo with { PosicaoNoDocumento = 1 }, primeiro with { PosicaoNoDocumento = 2 }], PartesNovas)
            .Should().BeEmpty();
    }

    [Fact]
    public void Conferir_MotivoEmEtapaNova_AceitaSemJustificativa()
    {
        MotivoNoDocumento motivo = new(3, null, "nova-etapa", "TIPO", "CODIGO", null);
        MotivosDaRetificacao.Conferir([], [motivo], PartesNovas).Should().BeEmpty();
    }

    [Theory]
    [InlineData("existente")]
    [InlineData("desconhecida")]
    public void Conferir_MotivoNovoForaDeParteNova_RecusaNaPosicaoEnviada(string fase)
    {
        IReadOnlyList<FieldError> recusas = MotivosDaRetificacao.Conferir([], [Motivo(7, fase, "A", null)], PartesNovas);
        recusas.Should().ContainSingle().Which.Field.Should().Be("/motivosDeDecisao/7");
        recusas[0].Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    [Fact]
    public void Conferir_MotivoPublicadoRetirado_RecusaNaLista()
    {
        IReadOnlyList<FieldError> recusas = MotivosDaRetificacao.Conferir([Motivo(4, "existente", "A", null)], [], PartesNovas);
        recusas.Should().ContainSingle().Which.Field.Should().Be("/motivosDeDecisao");
    }

    [Fact]
    public void Conferir_JustificativaAlterada_RecusaNaPosicaoEnviada()
    {
        MotivoNoDocumento anterior = Motivo(0, "existente", "A", "antes");
        IReadOnlyList<FieldError> recusas = MotivosDaRetificacao.Conferir([anterior], [anterior with { PosicaoNoDocumento = 5, JustificativaDaInclusao = "depois" }], PartesNovas);
        recusas.Should().ContainSingle().Which.Field.Should().Be("/motivosDeDecisao/5");
    }

    [Fact]
    public void Conferir_MotivoPublicadoDuplicado_RecusaDuplicata()
    {
        MotivoNoDocumento anterior = Motivo(0, "existente", "A", null);
        IReadOnlyList<FieldError> recusas = MotivosDaRetificacao.Conferir([anterior], [anterior, anterior with { PosicaoNoDocumento = 1 }], PartesNovas);
        recusas.Should().ContainSingle().Which.Field.Should().Be("/motivosDeDecisao/1");
    }

    [Fact]
    public void Conferir_CorteGenerico_IgnoraSomenteBlocoDosMotivos()
    {
        AlteracoesDoDocumento alteracoes = new([
            new("/motivosDeDecisao", null, "motivosDeDecisao/0/codigo", "/motivosDeDecisao/0/codigo", TipoDaAlteracao.CampoAlterado),
            new("/outro", null, "outro", "/outro", TipoDaAlteracao.CampoAlterado)]);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes).Select(static erro => erro.Field).Should().Equal("/outro");
    }

    private static MotivoNoDocumento Motivo(int posicao, string fase, string codigo, string? justificativa) =>
        new(posicao, fase, null, "TIPO", codigo, justificativa);
}
