namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

public sealed class MomentoDaConferenciaTests
{
    [Fact]
    public void Publicacao_FormularioCompleto_JulgaTodasAsPartesEFase()
    {
        MomentoDaConferencia momento = MomentoDaConferencia.Publicacao;
        momento.JulgaPaginas.Should().BeTrue();
        momento.JulgaItens.Should().BeTrue();
        momento.JulgaTermos.Should().BeTrue();
        momento.AdiaFase.Should().BeFalse();
    }

    [Fact]
    public void Gravacao_CadaParte_JulgaSomenteOConteudoEnviado()
    {
        MomentoDaConferencia.GravacaoDoCabecalho.JulgaPaginas.Should().BeTrue();
        MomentoDaConferencia.GravacaoDoCabecalho.JulgaItens.Should().BeFalse();
        MomentoDaConferencia.GravacaoDoCabecalho.JulgaTermos.Should().BeFalse();
        MomentoDaConferencia.GravacaoDosItens.JulgaPaginas.Should().BeFalse();
        MomentoDaConferencia.GravacaoDosItens.JulgaItens.Should().BeTrue();
        MomentoDaConferencia.GravacaoDosItens.JulgaTermos.Should().BeFalse();
        MomentoDaConferencia.GravacaoDosTermos.JulgaPaginas.Should().BeFalse();
        MomentoDaConferencia.GravacaoDosTermos.JulgaItens.Should().BeFalse();
        MomentoDaConferencia.GravacaoDosTermos.JulgaTermos.Should().BeTrue();
    }

    [Fact]
    public void Criacao_FormularioComItens_JulgaPaginasEItensEAdiaFase()
    {
        MomentoDaConferencia momento = MomentoDaConferencia.CriacaoDoFormulario;
        momento.JulgaPaginas.Should().BeTrue();
        momento.JulgaItens.Should().BeTrue();
        momento.JulgaTermos.Should().BeFalse();
        momento.AdiaFase.Should().BeTrue();
    }

    [Fact]
    public void Gravacao_RemocaoEModelo_JulgaAsPartesDaOperacaoEAdiaFase()
    {
        MomentoDaConferencia[] momentos = [MomentoDaConferencia.GravacaoDoCabecalho, MomentoDaConferencia.GravacaoDosItens,
            MomentoDaConferencia.GravacaoDosTermos, MomentoDaConferencia.RemocaoDeFormulario, MomentoDaConferencia.AplicacaoDeModelo];
        momentos.Should().OnlyContain(m => m.AdiaFase);
        MomentoDaConferencia.RemocaoDeFormulario.JulgaPaginas.Should().BeFalse();
        MomentoDaConferencia.RemocaoDeFormulario.JulgaItens.Should().BeFalse();
        MomentoDaConferencia.RemocaoDeFormulario.JulgaTermos.Should().BeFalse();
        MomentoDaConferencia.AplicacaoDeModelo.JulgaPaginas.Should().BeTrue();
        MomentoDaConferencia.AplicacaoDeModelo.JulgaItens.Should().BeTrue();
        MomentoDaConferencia.AplicacaoDeModelo.JulgaTermos.Should().BeTrue();
    }
}
