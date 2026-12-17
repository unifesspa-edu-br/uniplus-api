namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A configuração inteira que a leitura do documento montou, com a origem que liga cada parte à posição em que veio e guarda as
/// partes que a leitura recusou, e os motivos de decisão escolhidos para a versão que nasce. É o único ponto que reúne as leituras
/// dos blocos: a identificação, as fases, as etapas, a classificação, as vagas, as exigências, a coleta, a divulgação e a taxa, a
/// prova presencial, a importação do resultado, o cadastro de reserva com a manifestação e os motivos. O identificador de fase e de
/// etapa só existe em memória e liga a chave citada à parte do documento. A parte que a leitura recusou fica fora e suspende só o
/// que depende dela; a chave que nenhuma parte do documento declara recusa a parte de quem a cita. A prova presencial segue lida à
/// parte porque a conferência dos municípios no Geo parte da leitura dela. Os assinantes das fases não adotadas também são preservados para conferência.
/// </summary>
/// <param name="Configuracao">A configuração declarada, com a origem das partes.</param>
/// <param name="MotivosEscolhidos">Os motivos de decisão do documento, cada um com o motivo de origem do catálogo.</param>
/// <param name="ProvaPresencial">A prova presencial lida, com o limite de municípios que a conferiu.</param>
public sealed record ConfiguracaoLida(
    ConfiguracaoDeclarada Configuracao, IReadOnlyList<MotivoEscolhidoComOrigem> MotivosEscolhidos, ProvaPresencialLida ProvaPresencial)
{
    /// <summary>O catálogo lido para conferir as opções dos dados.</summary>
    public IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> DadosParaOpcoes { get; init; } = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal);

    /// <summary>As listas de assinantes das fases não adotadas, nas posições e chaves do documento.</summary>
    public IReadOnlyList<AssinantesDeFaseNaoAdotada> FasesNaoAdotadasComAssinantes { get; init; } = [];

    /// <summary>Lê o documento contra os cadastros citados, lidos antes num instante único, e acumula as recusas por bloco, na ordem em que os blocos são montados.</summary>
    /// <param name="numeroDaVersaoQueNasce">O número da versão do edital em que entram os motivos de decisão do documento.</param>
    /// <param name="limiteDeMunicipiosDeProva">O limite técnico de municípios de prova por processo.</param>
    public static ConfiguracaoLida Ler(
        DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, int numeroDaVersaoQueNasce, int limiteDeMunicipiosDeProva)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);

        CronogramaEAvaliacaoLidos estrutura = CronogramaEAvaliacaoLidos.Ler(declaracoes, cadastros);
        CorpoDaConfiguracaoLido corpo = CorpoDaConfiguracaoLido.Ler(declaracoes, cadastros, estrutura);
        ComplementosDaConfiguracaoLidos complementos = ComplementosDaConfiguracaoLidos.Ler(declaracoes, cadastros, estrutura, numeroDaVersaoQueNasce, limiteDeMunicipiosDeProva);
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir([.. estrutura.Origens(), .. corpo.Origens(), .. complementos.Origens()]);

        return new(Montar(estrutura, corpo, complementos, origem), complementos.Motivos.Escolhidos, complementos.ProvaPresencial)
        { DadosParaOpcoes = cadastros.Catalogo.DadosParaOpcoes, FasesNaoAdotadasComAssinantes = estrutura.Fases.AssinantesDasFasesNaoAdotadas };
    }

    private static ConfiguracaoDeclarada Montar(
        CronogramaEAvaliacaoLidos estrutura, CorpoDaConfiguracaoLido corpo, ComplementosDaConfiguracaoLidos complementos, OrigemNoDocumento origem) => new(
        estrutura.Identificacao.Identidade,
        Cronograma(estrutura),
        Avaliacao(estrutura),
        corpo.Vagas.Vagas,
        corpo.Exigencias.Exigencias,
        corpo.Coleta.Coleta,
        corpo.DivulgacaoETaxa.DivulgacaoETaxa)
        {
            ProvaPresencial = complementos.ProvaPresencial.Declaracao,
            ImportacaoDoResultado = complementos.Importacao.Declaracao,
            CadastroDeReserva = complementos.Reserva.CadastroDeReserva ?? CadastroDeReservaPorChamada.SemReserva,
            ManifestacaoDeInteresse = complementos.Reserva.ManifestacaoDeInteresse,
            MotivosDeDecisao = [.. complementos.Motivos.Escolhidos.Select(static motivo => MotivoDeDecisaoDeclarado.DaEscolha(motivo.Escolhido))],
            Origem = origem,
        };
    private static CronogramaDeclarado Cronograma(CronogramaEAvaliacaoLidos estrutura) =>
        new(estrutura.Identificacao.Localidade, estrutura.Identificacao.AlgoritmoDeContagem, estrutura.Fases.Fases)
        {
            ConferenciasDasBancas = estrutura.Fases.ConferenciasDasBancas,
        };

    private static AvaliacaoDeclarada Avaliacao(CronogramaEAvaliacaoLidos estrutura) =>
        new(estrutura.Etapas.Etapas, estrutura.Classificacao.Criterios, estrutura.Classificacao.Classificacao)
        {
            ConferenciasDasBancas = estrutura.Etapas.ConferenciasDasBancas,
        };

}
