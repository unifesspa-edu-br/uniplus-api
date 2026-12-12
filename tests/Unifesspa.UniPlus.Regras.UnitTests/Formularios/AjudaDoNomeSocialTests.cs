namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;

public sealed class AjudaDoNomeSocialTests
{
    private const string Pergunta = "Nome social é o nome pelo qual a pessoa travesti ou transexual se identifica e é reconhecida socialmente (Decreto nº 8.727/2016). Não é apelido. Selecione “Não” se esse não for o seu caso.";
    private const string Opcao = "Confirmo que sou uma pessoa travesti ou transexual, identificada e reconhecida socialmente assim.";
    private const string Gravada = "Ajuda gravada.";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ajuda_Inscricao_OrientaPerguntaEOpcao(bool obrigatorio)
    {
        DeclaracaoDoFormulario declaracao = new(true, obrigatorio);
        ConjuntoBasicoDaInscricao.AjudaDoCampo(declaracao, ConjuntoBasicoDaInscricao.DesejaNomeSocial, Gravada).Should().Be(Pergunta);
        ConjuntoBasicoDaInscricao.AjudaDaOpcaoSim(declaracao, ConjuntoBasicoDaInscricao.DesejaNomeSocial).Should().Be(Opcao);
    }

    [Fact]
    public void Ajuda_OutraFase_PreservaAjudaGravada()
    {
        DeclaracaoDoFormulario declaracao = new(false, true);
        ConjuntoBasicoDaInscricao.AjudaDoCampo(declaracao, ConjuntoBasicoDaInscricao.DesejaNomeSocial, Gravada).Should().Be(Gravada);
        ConjuntoBasicoDaInscricao.AjudaDaOpcaoSim(declaracao, ConjuntoBasicoDaInscricao.DesejaNomeSocial).Should().BeNull();
    }

    [Fact]
    public void Ajuda_OutroDadoSimOuNao_NaoOrientaOpcao() =>
        ConjuntoBasicoDaInscricao.AjudaDaOpcaoSim(DeclaracaoDoFormulario.DaInscricao, "CERTIFICADO").Should().BeNull();

    [Fact]
    public void Ajuda_NomeSocial_MantemOrientacaoDaConta() =>
        ConjuntoBasicoDaInscricao.AjudaDoCampo(DeclaracaoDoFormulario.DaInscricao, ConjuntoBasicoDaInscricao.NomeSocial, null)
            .Should().Be("Vem da sua conta e não pode ser alterado aqui. Para cadastrar ou alterar, salve a inscrição, acesse Meu perfil no menu da sua conta e depois volte para concluir.");

    [Fact]
    public void Ajuda_Textos_RespeitamLimite()
    {
        ConjuntoBasicoDaInscricao.AjudaDoCampo(DeclaracaoDoFormulario.DaInscricao, ConjuntoBasicoDaInscricao.DesejaNomeSocial, null)!.Length
            .Should().BeLessThanOrEqualTo(FormaDoItem.AjudaMaxLength);
        ConjuntoBasicoDaInscricao.AjudaDaOpcaoSim(DeclaracaoDoFormulario.DaInscricao, ConjuntoBasicoDaInscricao.DesejaNomeSocial)!.Length
            .Should().BeLessThanOrEqualTo(FormaDoItem.AjudaMaxLength);
    }
}
