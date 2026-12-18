namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>
/// O início das quatro fases dos processos já publicados (inscrição, homologação das inscrições, classificação e resultado
/// final), com as datas do cronograma de cada um, sem marca de fase no mesmo momento da anterior: cada fase só começa quando
/// a anterior está concluída, e a classificação espera o resultado definitivo da homologação.
/// </summary>
public sealed class InicioDasFasesDosProcessosPublicadosTests
{
    private const string Inscricao = "inscrição";
    private const string Homologacao = "homologação";
    private const string Classificacao = "classificação";
    private const string ResultadoFinal = "resultado final";

    [Theory(DisplayName = "Em 17 de dezembro só a inscrição começou")]
    [InlineData("PSR 2027")]
    [InlineData("Medicina 2027")]
    public void EmDezembro_SoAInscricaoComecou(string processo)
    {
        new CronogramaPublicado(processo).Iniciadas(null, Em("2026-12-17T12:00:00Z")).Should().Equal(Inscricao);
    }

    [Theory(DisplayName = "A homologação começa em 18 de janeiro às 03:00, com a inscrição encerrada, e não um segundo antes")]
    [InlineData("PSR 2027")]
    [InlineData("Medicina 2027")]
    public void Homologacao_ComecaNoInstanteDaDataComAInscricaoEncerrada(string processo)
    {
        CronogramaPublicado cronograma = new(processo);

        cronograma.Iniciadas(null, Em("2027-01-18T02:59:59Z")).Should().Equal(Inscricao);
        cronograma.Iniciadas(null, Em("2027-01-18T03:00:00Z")).Should().Equal(Inscricao, Homologacao);
    }

    [Theory(DisplayName = "A classificação em 22 de janeiro às 03:00 só começa com o definitivo da homologação já publicado")]
    [InlineData("PSR 2027")]
    [InlineData("Medicina 2027")]
    public void Classificacao_SoComecaComODefinitivoDaHomologacaoPublicado(string processo)
    {
        CronogramaPublicado cronograma = new(processo);

        cronograma.Iniciadas(Em("2027-01-21T15:00:00Z"), Em("2027-01-22T03:00:00Z")).Should().Equal(Inscricao, Homologacao, Classificacao);
        cronograma.Iniciadas(null, Em("2027-01-22T03:00:00Z")).Should().Equal(Inscricao, Homologacao);
        cronograma.Iniciadas(null, Em("2027-01-25T12:00:00Z")).Should().Equal(Inscricao, Homologacao);
    }

    [Theory(DisplayName = "O definitivo da homologação publicado durante o período da classificação a inicia no instante da publicação")]
    [InlineData("PSR 2027")]
    [InlineData("Medicina 2027")]
    public void Classificacao_ComecaNoInstanteDoDefinitivoPublicadoNoPeriodo(string processo)
    {
        CronogramaPublicado cronograma = new(processo);
        DateTimeOffset publicado = Em("2027-01-25T10:00:00Z");

        cronograma.Iniciadas(publicado, Em("2027-01-25T09:59:59Z")).Should().Equal(Inscricao, Homologacao);
        cronograma.Iniciadas(publicado, Em("2027-01-25T10:00:00Z")).Should().Equal(Inscricao, Homologacao, Classificacao);
    }

    [Theory(DisplayName = "O definitivo da homologação publicado depois do fim da classificação não a inicia, e o resultado final continua esperando")]
    [InlineData("PSR 2027")]
    [InlineData("Medicina 2027")]
    public void Classificacao_DefinitivoDepoisDoFim_NaoComecaNemLiberaOResultadoFinal(string processo)
    {
        new CronogramaPublicado(processo).Iniciadas(Em("2027-01-27T10:00:00Z"), Em("2027-01-28T12:00:00Z")).Should().Equal(Inscricao, Homologacao);
    }

    [Theory(DisplayName = "O resultado final começa em 26 de janeiro às 03:00 se a classificação começou e passou do fim, e não um segundo antes")]
    [InlineData("PSR 2027", "2027-01-21T15:00:00Z")]
    [InlineData("PSR 2027", "2027-01-25T10:00:00Z")]
    [InlineData("Medicina 2027", "2027-01-21T15:00:00Z")]
    [InlineData("Medicina 2027", "2027-01-25T10:00:00Z")]
    public void ResultadoFinal_ComecaQuandoAClassificacaoComecouEPassouDoFim(string processo, string definitivoDaHomologacao)
    {
        CronogramaPublicado cronograma = new(processo);

        cronograma.Iniciadas(Em(definitivoDaHomologacao), Em("2027-01-26T02:59:59Z")).Should().Equal(Inscricao, Homologacao, Classificacao);
        cronograma.Iniciadas(Em(definitivoDaHomologacao), Em("2027-01-26T03:00:00Z")).Should().Equal(Inscricao, Homologacao, Classificacao, ResultadoFinal);
    }

    [Theory(DisplayName = "O resultado final não começa em 26 de janeiro às 03:00 se a classificação não começou")]
    [InlineData("PSR 2027")]
    [InlineData("Medicina 2027")]
    public void ResultadoFinal_ClassificacaoNaoComecou_Espera(string processo)
    {
        new CronogramaPublicado(processo).Iniciadas(null, Em("2027-01-26T03:00:00Z")).Should().Equal(Inscricao, Homologacao);
    }

    private static DateTimeOffset Em(string instante) => DateTimeOffset.Parse(instante, CultureInfo.InvariantCulture);

    // O cronograma publicado do processo: as datas de cada fase como estão no documento de configuração.
    private sealed class CronogramaPublicado
    {
        private const string ResultadoDaHomologacao = "RESULTADO_HOMOLOGACAO_INSCRICOES";

        private readonly FaseDaVersaoPublicada[] _fases;

        internal CronogramaPublicado(string processo)
        {
            (DateTimeOffset inicio, DateTimeOffset fim) = processo == "PSR 2027"
                ? (Em("2026-12-11T03:00:00Z"), Em("2027-01-12T02:59:59Z"))
                : (Em("2026-12-16T03:00:00Z"), Em("2027-01-17T02:59:59Z"));

            _fases =
            [
                UmaFaseComPeriodo(inicio, fim),
                UmaFaseComPeriodo(Em("2027-01-18T03:00:00Z"), Em("2027-01-22T02:59:59Z")).ComDefinitivos(ResultadoDaHomologacao),
                UmaFaseComPeriodo(Em("2027-01-22T03:00:00Z"), Em("2027-01-26T02:59:59Z")),
                UmaFaseComPeriodo(Em("2027-01-26T03:00:00Z"), Em("2027-01-29T14:59:59Z")),
            ];
        }

        // As fases iniciadas no instante, na ordem do cronograma, dado quando o definitivo da homologação foi publicado.
        internal IEnumerable<string> Iniciadas(DateTimeOffset? definitivoDaHomologacao, DateTimeOffset agora)
        {
            HashSet<Guid> iniciadas = Inicio([VersaoComFases(_fases, vigenteAPartirDe: Em("2026-12-01T00:00:00Z"))], Dados(definitivoDaHomologacao)).FasesIniciadas(agora);
            string[] nomes = [Inscricao, Homologacao, Classificacao, ResultadoFinal];

            return nomes.Where((_, posicao) => iniciadas.Contains(_fases[posicao].TipoFaseOrigemId));
        }

        private DadosDoInicioDasFases Dados(DateTimeOffset? definitivoDaHomologacao) =>
            definitivoDaHomologacao is { } publicado
                ? SemDados with { Atos = [PublicacaoDoDefinitivo(_fases[1], ResultadoDaHomologacao, publicado)] }
                : SemDados;
    }
}
