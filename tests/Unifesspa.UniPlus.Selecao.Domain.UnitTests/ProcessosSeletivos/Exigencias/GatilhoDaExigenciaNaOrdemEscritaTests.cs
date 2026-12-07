namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta.DocumentoDaColetaEDasExigenciasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

/// <summary>
/// A condição de aplicação da exigência guarda a posição em que a cláusula e a condição foram escritas, e a recusa aponta essa
/// posição, mesmo quando o conteúdo ordenaria as condições de outro modo e quando uma exigência anterior foi recusada na leitura.
/// </summary>
public sealed class GatilhoDaExigenciaNaOrdemEscritaTests
{
    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    private static readonly JsonElement Um = JsonSerializer.SerializeToElement(1);

    private static readonly CatalogoDosDadosCitados DadoDeResidenciaSoNoResultado =
        new(new Dictionary<string, string> { [TempoDeResidencia] = "RESULTADO" }, [], new Dictionary<string, IReadOnlyCollection<string>>());

    private static ExigenciaNoDocumento ComDuasClausulas(int posicao) =>
        Exigencia(posicao, $"identidade_{posicao}").Condicional(
            [Condicao(TempoDeResidencia, "MENOR_IGUAL", Um), Condicao(Renda, "MENOR_IGUAL", Um)],
            [Condicao(Renda, "MENOR_IGUAL", Um)]);

    private static string?[] Ponteiros(ConfiguracaoDeclarada configuracao)
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao, DadoDeResidenciaSoNoResultado);
        IReadOnlyList<FieldError> recusas = ConferenciaDosGatilhosDasExigencias.Conferir(conhecimento, GatilhoDaExigencia.DaConfiguracao(configuracao), NenhumDado);

        return [.. PonteiroNoDocumento.Converter(recusas, configuracao.Origem).Select(static recusa => recusa.Field)];
    }

    private static FormularioNoDocumento Inscricao() => DoFormulario(0, ExigenciasLidasDeTeste.Formulario, ExigenciasLidasDeTeste.FaseDeInscricao).ComItens(Item(0, Renda, 1));

    [Fact(DisplayName = "O dado posterior escrito primeiro na primeira cláusula aponta a primeira condição, ainda que o conteúdo o ordenasse depois")]
    public void DadoPosterior_EscritoPrimeiro_ApontaAPrimeiraCondicao()
    {
        ConfiguracaoDeclarada configuracao = LerConfiguracao([Inscricao()], new ExigenciasNoDocumento([ComDuasClausulas(0)], []));

        Ponteiros(configuracao).Should().Equal("/documentosExigidos/exigencias/0/condicoes/0/0/codigoDoDado");
    }

    [Fact(DisplayName = "A exigência depois de uma recusada na leitura mantém a posição enviada na condição recusada")]
    public void ExigenciaDepoisDeUmaRecusada_MantemAPosicaoEnviada()
    {
        ExigenciaNoDocumento recusada = Exigencia(0, "recusada", tipo: "TIPO_QUE_NAO_EXISTE");
        ConfiguracaoDeclarada configuracao = LerConfiguracao([Inscricao()], new ExigenciasNoDocumento([recusada, ComDuasClausulas(1)], []));

        Ponteiros(configuracao).Should().Equal("/documentosExigidos/exigencias/1/condicoes/0/0/codigoDoDado");
    }
}
