namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using static FaseDaRetificacaoDeTeste;

public sealed class AssinantesAntesEDepoisTests
{
    [Fact]
    public void ListaOmitidaDaFaseComAssinantes_EntradaComAntesEAgoraVazio()
    {
        FaseCronograma fase = FaseComAssinantes(1, "RESULTADO", ["conta_a", "conta_b"], Preliminar("RESULTADO"));
        FaseNoDocumento declarada = DocumentoLidoDeTeste.Fase(0, fase.Chave.Valor) with { Assinantes = null };
        IReadOnlyList<AssinantesAntesEDepois> resultado = AssinantesAntesEDepois.Das(
            new([AlteracaoDeAssinantes(fase)]), DocumentoLidoDeTeste.Documento(declarada), [fase], [fase]);
        AssinantesAntesEDepois unica = resultado.Should().ContainSingle().Subject;
        unica.ChaveDaFase.Should().Be(fase.Chave.Valor);
        unica.NomeDaFase.Should().Be(fase.TipoFaseNome);
        unica.Antes.Should().Equal("conta_a", "conta_b");
        unica.Agora.Should().BeEmpty();
    }

    [Fact]
    public void ListaVaziaDaFase_DaMesmaEntradaQueAListaOmitida()
    {
        FaseCronograma fase = FaseComAssinantes(1, "RESULTADO", ["conta_a"], Preliminar("RESULTADO"));
        FaseNoDocumento vazia = DocumentoLidoDeTeste.Fase(0, fase.Chave.Valor) with { Assinantes = [] };
        IReadOnlyList<AssinantesAntesEDepois> resultado = AssinantesAntesEDepois.Das(
            new([AlteracaoDeAssinantes(fase)]), DocumentoLidoDeTeste.Documento(vazia), [fase], [fase]);
        AssinantesAntesEDepois unica = resultado.Should().ContainSingle().Subject;
        unica.Antes.Should().Equal("conta_a");
        unica.Agora.Should().BeEmpty();
    }

    [Fact]
    public void OrdemDasAlteracoes_PreservaAOrdemDasFases()
    {
        FaseCronograma primeira = FaseComAssinantes(1, "PRIMEIRA", ["conta_a"], Preliminar("ATO"));
        FaseCronograma segunda = FaseComAssinantes(2, "SEGUNDA", ["conta_b"], Preliminar("ATO"));
        DeclaracoesDoDocumento declaracoes = DocumentoLidoDeTeste.Documento(
            DocumentoLidoDeTeste.Fase(0, primeira.Chave.Valor) with { Assinantes = null },
            DocumentoLidoDeTeste.Fase(1, segunda.Chave.Valor) with { Assinantes = null });
        IReadOnlyList<AssinantesAntesEDepois> resultado = AssinantesAntesEDepois.Das(
            new([AlteracaoDeAssinantes(segunda), AlteracaoDeAssinantes(primeira)]), declaracoes, [primeira, segunda], [primeira, segunda]);
        resultado.Select(entrada => entrada.ChaveDaFase).Should().Equal(segunda.Chave.Valor, primeira.Chave.Valor);
    }

    [Fact]
    public void VariasDiferencasDaMesmaFase_DaoUmaEntrada()
    {
        FaseCronograma fase = FaseComAssinantes(1, "RESULTADO", ["conta_a"], Preliminar("RESULTADO"));
        AlteracoesDoDocumento.Alteracao primeira = AlteracaoDeAssinantes(fase);
        AlteracoesDoDocumento.Alteracao segunda = primeira with { Campo = "assinantes/1", Ponteiro = "/cronograma/fases/0/assinantes/1" };
        DeclaracoesDoDocumento declaracoes = DocumentoLidoDeTeste.Documento(
            DocumentoLidoDeTeste.Fase(0, fase.Chave.Valor) with { Assinantes = ["conta_a", "conta_b"] });
        IReadOnlyList<AssinantesAntesEDepois> resultado = AssinantesAntesEDepois.Das(
            new([primeira, segunda]), declaracoes, [fase], [fase]);
        AssinantesAntesEDepois unica = resultado.Should().ContainSingle().Subject;
        unica.Antes.Should().Equal("conta_a");
        unica.Agora.Should().Equal("conta_a", "conta_b");
    }

    [Fact]
    public void FaseIncluidaComLista_EntradaComAntesVazioEAgoraComOsCodigos()
    {
        AlteracoesDoDocumento.Alteracao incluida = new("/cronograma/fases", "nova", null, "/cronograma/fases/1", TipoDaAlteracao.ParteIncluida);
        DeclaracoesDoDocumento declaracoes = DocumentoLidoDeTeste.Documento(
            DocumentoLidoDeTeste.Fase(1, "nova") with { Assinantes = ["conta_x"] });
        IReadOnlyList<AssinantesAntesEDepois> resultado = AssinantesAntesEDepois.Das(new([incluida]), declaracoes, [], []);
        AssinantesAntesEDepois unica = resultado.Should().ContainSingle().Subject;
        unica.ChaveDaFase.Should().Be("nova");
        unica.Antes.Should().BeEmpty();
        unica.Agora.Should().Equal("conta_x");
    }

    [Fact]
    public void FaseIncluidaSemLista_EntradaComAntesEAgoraVazios()
    {
        AlteracoesDoDocumento.Alteracao incluida = new("/cronograma/fases", "nova", null, "/cronograma/fases/1", TipoDaAlteracao.ParteIncluida);
        DeclaracoesDoDocumento declaracoes = DocumentoLidoDeTeste.Documento(
            DocumentoLidoDeTeste.Fase(1, "nova") with { Assinantes = null });
        IReadOnlyList<AssinantesAntesEDepois> resultado = AssinantesAntesEDepois.Das(new([incluida]), declaracoes, [], []);
        AssinantesAntesEDepois unica = resultado.Should().ContainSingle().Subject;
        unica.Antes.Should().BeEmpty();
        unica.Agora.Should().BeEmpty();
    }

    [Fact]
    public void FaseRetirada_NaoEntra()
    {
        FaseCronograma fase = FaseComAssinantes(1, "RESULTADO", ["conta_a"], Preliminar("RESULTADO"));
        AlteracoesDoDocumento.Alteracao retirada = new("/cronograma/fases", fase.Chave.Valor, null, "/cronograma/fases/0", TipoDaAlteracao.ParteRetirada);
        AssinantesAntesEDepois.Das(new([retirada]), DocumentoLidoDeTeste.Documento(), [fase], [fase]).Should().BeEmpty();
    }

    [Fact]
    public void ListaIdenticaSemAlteracaoDeAssinantes_NaoEntra()
    {
        FaseCronograma fase = FaseComAssinantes(1, "RESULTADO", ["conta_a"], Preliminar("RESULTADO"));
        AlteracoesDoDocumento.Alteracao outroCampo = new("/cronograma/fases", fase.Chave.Valor, "inicio", "/cronograma/fases/0/inicio", TipoDaAlteracao.CampoAlterado);
        DeclaracoesDoDocumento declaracoes = DocumentoLidoDeTeste.Documento(
            DocumentoLidoDeTeste.Fase(0, fase.Chave.Valor) with { Assinantes = ["conta_a"] });
        AssinantesAntesEDepois.Das(new([outroCampo]), declaracoes, [fase], [fase]).Should().BeEmpty();
    }

    private static AlteracoesDoDocumento.Alteracao AlteracaoDeAssinantes(FaseCronograma fase) =>
        new("/cronograma/fases", fase.Chave.Valor, "assinantes", "/cronograma/fases/0/assinantes", TipoDaAlteracao.CampoAlterado);
}
