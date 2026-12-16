namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ImportacaoDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ConfiguracaoLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaPorInteiraNaImportacaoDoResultadoTests
{
    private const string Codigo = "importacao_do_resultado";
    private const string Mensagem = "Importação do resultado declarada: relatórios e primeira fase depois da importação no cronograma";

    [Fact]
    public void Importacao_SemPrimeiraFaseEComFaseRecusada_ItemPendenteCitaFase()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(null, true);
        ItemConformidade item = Item(configuracao);

        ConferenciaDaImportacaoDoResultado.Julgar(configuracao).Causas.Should().BeEmpty();
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().Be(Mensagem + " (fases com declaração recusada: fase na posição 2 da lista de fases do documento)");
    }

    [Fact]
    public void Importacao_PrimeiraFaseValidaEOutraRecusada_ItemConformeSemCitacao()
    {
        ItemConformidade item = Item(Configuracao("inscricao", true));

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().Be(Mensagem);
    }

    [Fact]
    public void Importacao_SemFaseRecusada_MantemDecisaoEMensagem()
    {
        ItemConformidade ausente = Item(Configuracao(null, false));
        ItemConformidade presente = Item(Configuracao("resultado", false));

        ausente.Ok.Should().BeFalse();
        presente.Ok.Should().BeTrue();
        ausente.Mensagem.Should().Be(Mensagem);
        presente.Mensagem.Should().Be(Mensagem);
    }

    [Fact]
    public void Painel_FaseRecusada_MantemSequenciaECodigoDoItem()
    {
        string[] semPrimeira = Codigos(Configuracao(null, true));
        string[] comPrimeira = Codigos(Configuracao("inscricao", true));

        semPrimeira.Should().Equal(comPrimeira);
        semPrimeira.Should().ContainSingle(static codigo => codigo == Codigo);
        semPrimeira[^1].Should().Be(Codigo);
    }

    private static ConfiguracaoDeclarada Configuracao(string? primeiraFase, bool recusada)
    {
        DeclaracoesDoDocumento documento = DocumentoComMotivos() with
        {
            Fases = [Fase(0, "inscricao"), Fase(1, "resultado", recusada ? "INEXISTENTE" : "RESULTADO")],
            Importacao = new([new("INEP_RETORNO_ENEM", "v1")], primeiraFase),
        };
        return LerConfiguracao(documento).Configuracao;
    }

    private static ItemConformidade Item(ConfiguracaoDeclarada configuracao) =>
        ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Padrao).Single(static item => item.Codigo == Codigo);

    private static string[] Codigos(ConfiguracaoDeclarada configuracao) =>
        [.. ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Padrao).Select(static item => item.Codigo)];
}
