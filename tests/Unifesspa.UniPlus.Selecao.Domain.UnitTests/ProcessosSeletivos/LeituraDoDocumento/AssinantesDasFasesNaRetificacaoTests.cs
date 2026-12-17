namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AssinantesDasFasesNaRetificacaoTests
{
    [Fact]
    public void Ler_AssinantesAlterados_DevolveCodigosNaOrdemDoDocumentoUmaVezPorFase()
    {
        DeclaracoesDoDocumento documento = Documento(["conta_b", "conta_a"]);
        AssinantesDasFasesLidos lidos = Ler(documento, new([Mudanca(), Mudanca("assinantes/1")]));
        lidos.Itens.Should().ContainSingle().Which.Codigos.Should().Equal("conta_b", "conta_a");
    }

    [Fact]
    public void Ler_ListaOmitida_DevolveRetirada() => Ler(Documento(null), new([Mudanca("assinantes")])).Itens.Should().ContainSingle().Which.Codigos.Should().BeNull();

    [Fact]
    public void Ler_ListaVazia_DevolveRetirada() => Ler(Documento([]), new([Mudanca("assinantes")])).Itens.Should().ContainSingle().Which.Codigos.Should().BeNull();

    [Fact]
    public void Ler_FaseSemMudancaDeAssinantes_NaoDevolveFase() =>
        Ler(Documento(["conta_a"]), new([Mudanca("inicio")])).Itens.Should().BeEmpty();

    [Fact]
    public void Ler_FaseAusenteNoProcesso_IgnoraFase() =>
        Ler(Documento(["conta_a"]), new([Mudanca(chave: "ausente")])).Itens.Should().BeEmpty();

    [Fact]
    public void Ler_ListaIdenticaSemDiferencas_NaoDevolveFase() =>
        Ler(Documento(["conta_a"]), new([])).Itens.Should().BeEmpty();

    private static DeclaracoesDoDocumento Documento(IReadOnlyList<string>? codigos)
    {
        DeclaracoesDoDocumento documento = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        return documento with { Fases = [documento.Fases[0] with { Assinantes = codigos }, documento.Fases[1]] };
    }

    private static AssinantesDasFasesLidos Ler(DeclaracoesDoDocumento documento, AlteracoesDoDocumento alteracoes)
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(ConfiguracaoLidaDeTeste.DocumentoComMotivos()).Configuracao;
        return AssinantesDasFasesNaRetificacao.Ler(documento, configuracao, alteracoes);
    }

    private static AlteracoesDoDocumento.Alteracao Mudanca(string campo = "assinantes/0", string chave = "inscricao") =>
        new("/cronograma/fases", chave, campo, $"/cronograma/fases/0/{campo}", TipoDaAlteracao.CampoAlterado);
}
