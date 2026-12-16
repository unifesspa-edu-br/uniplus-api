namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// A configuração de um <see cref="ProcessoSeletivo"/> como o autor a declarou, num instante: é o que as regras da
/// configuração recebem no lugar da raiz. Só a raiz a produz (<see cref="ProcessoSeletivo.Declaracao"/>), com cópias das
/// coleções do agregado, de modo que uma mutação posterior da raiz não altera uma declaração já tirada. A posição de um
/// item é o índice dele na lista, e a origem (<see cref="Origem"/>) liga essa posição à do documento recebido.
/// </summary>
public sealed class ConfiguracaoDeclarada
{
    internal ConfiguracaoDeclarada(
        IdentidadeDoProcessoDeclarada identidade,
        CronogramaDeclarado cronograma,
        AvaliacaoDeclarada avaliacao,
        VagasDeclaradas vagas,
        ExigenciasDeclaradas exigencias,
        ColetaDeclarada coleta,
        DivulgacaoETaxaDeclaradas divulgacaoETaxa)
    {
        Identidade = identidade;
        Cronograma = cronograma;
        Avaliacao = avaliacao;
        Vagas = vagas;
        Exigencias = exigencias;
        Coleta = coleta;
        DivulgacaoETaxa = divulgacaoETaxa;
    }

    public IdentidadeDoProcessoDeclarada Identidade { get; }

    public CronogramaDeclarado Cronograma { get; }

    public AvaliacaoDeclarada Avaliacao { get; }

    public IReadOnlyList<ChaveLocal> ChavesDasBancasRetiradas => [.. Cronograma.ChavesDasBancasRetiradas, .. Avaliacao.ChavesDasBancasRetiradas];

    public VagasDeclaradas Vagas { get; }

    public ExigenciasDeclaradas Exigencias { get; }

    public ColetaDeclarada Coleta { get; }

    public DivulgacaoETaxaDeclaradas DivulgacaoETaxa { get; }

    public DeclaracaoDaProvaPresencial? ProvaPresencial { get; internal init; }

    public DeclaracaoDaImportacaoDoResultado? ImportacaoDoResultado { get; internal init; }

    /// <summary>O cadastro de reserva por chamada; sem declaração, o processo não tem reserva em nenhuma chamada.</summary>
    public CadastroDeReservaPorChamada CadastroDeReserva { get; internal init; } = CadastroDeReservaPorChamada.SemReserva;

    /// <summary>A manifestação de interesse que o edital prevê; nula é a manifestação não prevista.</summary>
    public ManifestacaoDeInteresse? ManifestacaoDeInteresse { get; internal init; }

    public IReadOnlyList<MotivoDeDecisaoDeclarado> MotivosDeDecisao { get; internal init; } = [];

    /// <summary>
    /// Onde cada parte está no documento recebido e as partes que a leitura recusou; a declaração que vem da raiz tem a
    /// identidade: a posição de origem é a canônica e nada foi recusado.
    /// </summary>
    public OrigemNoDocumento Origem { get; internal init; } = OrigemNoDocumento.Identidade;

    /// <summary>A mesma configuração com a origem dada: a posição enviada de cada parte e as partes que a leitura do documento recusou.</summary>
    public ConfiguracaoDeclarada ComOrigemDoDocumento(OrigemNoDocumento origem)
    {
        ArgumentNullException.ThrowIfNull(origem);

        return Copiar(Cronograma, Avaliacao, Coleta, origem);
    }

    /// <summary>A configuração com as opções lidas do documento, preservadas até a conferência.</summary>
    public ConfiguracaoDeclarada ComOpcoesDoDocumento(IReadOnlyList<OpcoesDoDado> opcoes)
    {
        ColetaDeclarada coleta = ColetaDeclarada.ComOpcoesDosDados(opcoes, Coleta.Campos, Coleta.GruposColetados, Coleta.Formularios,
            Coleta.TermosExigidos, Coleta.RegrasDerivacao, Coleta.ReferenciaTemporalDados);
        return Copiar(Cronograma, Avaliacao, coleta, Origem);
    }

    /// <summary>A declaração com as novas fases e etapas ao fim das listas.</summary>
    public ConfiguracaoDeclarada ComPartesIncluidas(IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso> etapas, InclusoesLidas? inclusoes = null)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);
        CronogramaDeclarado cronograma = new(Cronograma.Localidade, Cronograma.AlgoritmoContagemPrazo, [.. Cronograma.CronogramaFases, .. fases])
        {
            ConferenciasDasBancas = Cronograma.ConferenciasDasBancas.Com(inclusoes?.ConferenciasDasFases ?? new([])),
            ChavesDasBancasRetiradas = Cronograma.ChavesDasBancasRetiradas,
        };
        AvaliacaoDeclarada avaliacao = new([.. Avaliacao.Etapas, .. etapas], Avaliacao.CriteriosDesempate, Avaliacao.Classificacao)
        {
            ConferenciasDasBancas = Avaliacao.ConferenciasDasBancas.Com(inclusoes?.ConferenciasDasEtapas ?? new([])),
            ChavesDasBancasRetiradas = Avaliacao.ChavesDasBancasRetiradas,
        };
        return Copiar(cronograma, avaliacao, Coleta, Origem);
    }

    internal ConfiguracaoDeclarada ComConferenciasDasBancas(
        ConferenciasDasBancasPorChave? dasFases, ConferenciasDasBancasPorChave? dasEtapas)
    {
        CronogramaDeclarado cronograma = new(Cronograma.Localidade, Cronograma.AlgoritmoContagemPrazo, Cronograma.CronogramaFases)
        {
            ConferenciasDasBancas = dasFases?.Com(Cronograma.ConferenciasDasBancas) ?? Cronograma.ConferenciasDasBancas,
            ChavesDasBancasRetiradas = Cronograma.ChavesDasBancasRetiradas,
        };
        AvaliacaoDeclarada avaliacao = new(Avaliacao.Etapas, Avaliacao.CriteriosDesempate, Avaliacao.Classificacao)
        {
            ConferenciasDasBancas = dasEtapas?.Com(Avaliacao.ConferenciasDasBancas) ?? Avaliacao.ConferenciasDasBancas,
            ChavesDasBancasRetiradas = Avaliacao.ChavesDasBancasRetiradas,
        };
        return Copiar(cronograma, avaliacao, Coleta, Origem);
    }

    internal ConfiguracaoDeclarada Depois(MudancaDaConfiguracao mudanca, GravacaoNoFormulario gravacao)
    {
        ArgumentNullException.ThrowIfNull(mudanca);
        ArgumentNullException.ThrowIfNull(gravacao);
        return Copiar(Cronograma, Avaliacao, ColetaDepois(mudanca, gravacao), Origem);
    }

    private ConfiguracaoDeclarada Copiar(CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, ColetaDeclarada coleta, OrigemNoDocumento origem) =>
        new(Identidade, cronograma, avaliacao, Vagas, Exigencias, coleta, DivulgacaoETaxa)
        {
            ProvaPresencial = ProvaPresencial,
            ImportacaoDoResultado = ImportacaoDoResultado,
            CadastroDeReserva = CadastroDeReserva,
            ManifestacaoDeInteresse = ManifestacaoDeInteresse,
            MotivosDeDecisao = MotivosDeDecisao,
            Origem = origem,
        };

    private ColetaDeclarada ColetaDepois(MudancaDaConfiguracao mudanca, GravacaoNoFormulario gravacao)
    {
        Dictionary<DadoColetado, DadoColetado> camposNovos = new(ReferenceEqualityComparer.Instance);
        foreach (DadoColetado campo in mudanca.Campos.Entram)
            camposNovos[campo] = campo.NoFormulario(gravacao.Dono);
        List<FormularioProcesso> formularios = Trocar(Coleta.Formularios, mudanca.Formularios, static f => f);
        int indice = formularios.FindIndex(f => f.Id == gravacao.Dono.Id);
        if (indice >= 0 && !ReferenceEquals(gravacao.Dono, gravacao.Conteudo))
            formularios[indice] = gravacao.Dono.ComOConteudoDe(gravacao.Conteudo);
        return ColetaDeclarada.ComOpcoesDosDados(Coleta.OpcoesDosDados,
            Trocar(Coleta.Campos, mudanca.Campos, campo => camposNovos[campo]),
            Trocar(Coleta.GruposColetados, mudanca.GruposColetados, grupo => grupo.NoFormulario(gravacao.Dono, camposNovos)),
            formularios, Trocar(Coleta.TermosExigidos, mudanca.TermosExigidos, termo => termo.NoFormulario(gravacao.Dono)),
            Trocar(Coleta.RegrasDerivacao, mudanca.RegrasDerivacao, static regra => regra), Coleta.ReferenciaTemporalDados);
    }

    private static List<T> Trocar<T>(IReadOnlyList<T> anteriores, Troca<T> troca, Func<T, T> copiar)
        where T : class, IParteDoProcesso =>
        [.. anteriores.Where(parte => !troca.Saem.Contains(parte)), .. troca.Entram.Select(copiar)];

    /// <summary>As derivações configuradas e as que a oferta de vagas define.</summary>
    public IReadOnlyList<ConfiguracaoDerivacaoDado> DerivacoesEfetivas() =>
        DerivacoesDaOferta.Efetivas(Coleta.RegrasDerivacao, Vagas.DistribuicaoVagas);
}
