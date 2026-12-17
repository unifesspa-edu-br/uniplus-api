namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class MudancaNosAssinantesDaFaseTests
{
    [Theory]
    [InlineData("assinantes", "/cronograma/fases/0/assinantes")]
    [InlineData("assinantes/0", "/cronograma/fases/0/assinantes/0")]
    public void De_AssinantesDaFase_RetornaPonteiroDaLista(string campo, string ponteiro)
    {
        MudancaNosAssinantesDaFase? mudanca = MudancaNosAssinantesDaFase.De(new("/cronograma/fases", "fase", campo, ponteiro, TipoDaAlteracao.CampoAlterado));
        mudanca.Should().NotBeNull();
        mudanca!.ChaveDaFase.Should().Be("fase");
        mudanca.Ponteiro.Should().Be("/cronograma/fases/0/assinantes");
    }

    [Theory]
    [InlineData("/cronograma/fases", "nome")]
    [InlineData("/etapas", "assinantes/0")]
    [InlineData("/cronograma/fases", "assinantes/-1")]
    [InlineData("/cronograma/fases", "assinantes/outro")]
    public void De_OutroCampo_NaoReconhece(string bloco, string campo) =>
        MudancaNosAssinantesDaFase.De(new(bloco, "fase", campo, "/campo", TipoDaAlteracao.CampoAlterado)).Should().BeNull();

    [Theory]
    [InlineData(null, TipoDaAlteracao.CampoAlterado)]
    [InlineData("", TipoDaAlteracao.CampoAlterado)]
    [InlineData("fase", TipoDaAlteracao.ParteRetirada)]
    public void De_SemChaveOuCampoNaoAlterado_NaoReconhece(string? chave, TipoDaAlteracao tipo) =>
        MudancaNosAssinantesDaFase.De(new("/cronograma/fases", chave, "assinantes", "/assinantes", tipo)).Should().BeNull();
}
