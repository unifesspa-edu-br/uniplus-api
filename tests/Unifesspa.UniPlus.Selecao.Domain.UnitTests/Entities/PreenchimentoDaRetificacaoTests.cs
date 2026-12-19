namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PreenchimentoDaRetificacaoTests
{
    [Fact]
    public void Ler_SemBloco_NaoPlanejaPreenchimento()
    {
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), []);
        CadastrosCitadosNoDocumento cadastros = new(DateTimeOffset.UtcNow);
        PreenchimentoLido lido = PreenchimentoDaRetificacao.Ler(declaracoes, ApoioDaPublicacaoDoProcessoSeletivo.NovoProcessoConforme().Declaracao(), cadastros);
        lido.Preenchimento.Should().BeNull();
        lido.Origem().PartesRecusadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/preenchimentoDasVagas", true)]
    [InlineData("/preenchimentoDasVagas/quadroDeRemanejamento", true)]
    [InlineData("/vagas", false)]
    public void MudaOPreenchimento_ConformeBloco_IdentificaMudanca(string bloco, bool esperado)
    {
        AlteracoesDoDocumento alteracoes = new([new(bloco, null, null, bloco, TipoDaAlteracao.CampoAlterado)]);
        alteracoes.MudaOPreenchimento.Should().Be(esperado);
    }
}
