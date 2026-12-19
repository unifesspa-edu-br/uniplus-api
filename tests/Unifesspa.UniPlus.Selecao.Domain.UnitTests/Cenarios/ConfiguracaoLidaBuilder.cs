namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A configuração como o leitor do documento a entrega, partindo da declaração de um processo conforme: a fase, a etapa e a
/// identificação entram sem a conferência da gravação, e quem recusa é a conferência de publicação. Cada método descreve a
/// única diferença que o cenário traz.
/// </summary>
internal sealed class ConfiguracaoLidaBuilder
{
    private readonly ConfiguracaoDeclarada _base;
    private readonly List<FaseCronograma> _fases;
    private readonly List<EtapaProcesso> _etapas;
    private IdentidadeDoProcessoDeclarada _identidade;
    private LocalidadeRegente? _localidade;
    private ReferenciaRegra? _algoritmoDeContagem;
    private bool _comProvaPresencial = true;
    private bool _comModalidades = true;
    private bool _semPreenchimento;
    private bool _semOfertas;
    private OrigemNoDocumento _origem = OrigemNoDocumento.Identidade;

    private ConfiguracaoLidaBuilder(ConfiguracaoDeclarada declaracao)
    {
        _base = declaracao;
        _identidade = declaracao.Identidade;
        _localidade = declaracao.Cronograma.Localidade;
        _algoritmoDeContagem = declaracao.Cronograma.AlgoritmoContagemPrazo;
        _fases = [.. declaracao.Cronograma.CronogramaFases];
        _etapas = [.. declaracao.Avaliacao.Etapas];
    }

    internal static ConfiguracaoLidaBuilder Do(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);

        return new(processo.Declaracao());
    }

    internal ConfiguracaoLidaBuilder ComFase(FaseCronograma fase)
    {
        _fases.Add(fase);

        return this;
    }

    internal ConfiguracaoLidaBuilder TrocandoFase(string codigo, FaseCronograma nova)
    {
        _fases[_fases.FindIndex(fase => fase.Codigo == codigo)] = nova;

        return this;
    }

    internal ConfiguracaoLidaBuilder ComEtapa(EtapaProcesso etapa)
    {
        _etapas.Add(etapa);

        return this;
    }

    internal ConfiguracaoLidaBuilder SemEtapas()
    {
        _etapas.Clear();

        return this;
    }

    internal ConfiguracaoLidaBuilder SemNome()
    {
        _identidade = new IdentidadeDoProcessoDeclarada(
            null, _identidade.OrigemCandidatos, _identidade.IdentificadorLegivel, _identidade.TipoProcesso, _identidade.UnidadeAdministradora);

        return this;
    }

    internal ConfiguracaoLidaBuilder SemIdentificador()
    {
        _identidade = new IdentidadeDoProcessoDeclarada(
            _identidade.Nome, _identidade.OrigemCandidatos, null, _identidade.TipoProcesso, _identidade.UnidadeAdministradora);

        return this;
    }

    internal ConfiguracaoLidaBuilder SemLocalidade()
    {
        _localidade = null;

        return this;
    }

    internal ConfiguracaoLidaBuilder SemAlgoritmoDeContagem()
    {
        _algoritmoDeContagem = null;

        return this;
    }

    internal ConfiguracaoLidaBuilder SemModalidades()
    {
        _comModalidades = false;
        return this;
    }

    internal ConfiguracaoLidaBuilder SemPreenchimento(bool semOfertas = false)
    {
        _semPreenchimento = true;
        _semOfertas = semOfertas;
        return this;
    }

    internal ConfiguracaoLidaBuilder SemProvaPresencial()
    {
        _comProvaPresencial = false;

        return this;
    }

    internal ConfiguracaoLidaBuilder ComOrigem(OrigemNoDocumento origem)
    {
        _origem = origem;

        return this;
    }

    internal ConfiguracaoDeclarada Montar() => new(
        _identidade,
        CronogramaLido(),
        AvaliacaoLida(),
        VagasLidas(),
        _base.Exigencias,
        _base.Coleta,
        _base.DivulgacaoETaxa)
    {
        ProvaPresencial = _comProvaPresencial ? _base.ProvaPresencial : null,
        ImportacaoDoResultado = _base.ImportacaoDoResultado,
        CadastroDeReserva = _base.CadastroDeReserva,
        ManifestacaoDeInteresse = _base.ManifestacaoDeInteresse,
        MotivosDeDecisao = _base.MotivosDeDecisao,
        Origem = _origem,
    };
    private VagasDeclaradas VagasLidas() => !_semPreenchimento ? _base.Vagas : new(
        _semOfertas ? [] : _base.Vagas.DistribuicaoVagas, _base.Vagas.OpcoesDeCurso, _base.Vagas.AplicaFada,
        _base.Vagas.Fada, _base.Vagas.Cascata, _base.Vagas.AtendimentoEspecializado, null);

    private CronogramaDeclarado CronogramaLido() => new(_localidade, _algoritmoDeContagem, _fases)
    {
        ConferenciasDasBancas = new(_fases.SelectMany(static parte => parte.BancasRequeridas).Select(banca => new ConferenciaDaBancaDeclarada(
            banca.Chave, ModalidadesDaBanca(), []))),
    };

    private AvaliacaoDeclarada AvaliacaoLida() => new(_etapas, _base.Avaliacao.CriteriosDesempate, _base.Avaliacao.Classificacao)
    {
        ConferenciasDasBancas = new(_etapas.SelectMany(static parte => parte.Bancas).Select(banca => new ConferenciaDaBancaDeclarada(
            banca.Chave, ModalidadesDaBanca(), []))),
    };

    private IReadOnlyList<ModalidadeDaConvocacaoCopiada>? ModalidadesDaBanca() => _comModalidades
        ? [.. _base.Vagas.DistribuicaoVagas.SelectMany(static oferta => oferta.Modalidades)
            .DistinctBy(static modalidade => modalidade.Codigo)
            .Select(static modalidade => ModalidadeDaConvocacaoCopiada.Criar(modalidade.Codigo, modalidade.ModalidadeOrigemId))]
        : null;

}
