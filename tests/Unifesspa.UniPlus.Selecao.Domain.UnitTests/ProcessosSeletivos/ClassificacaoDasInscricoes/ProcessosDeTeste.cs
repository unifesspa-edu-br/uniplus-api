namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que o processo do teste declara sobre a avaliação: a etapa do ENEM, as eliminações, o desempate e a classificação.</summary>
internal static class ProcessosDeTeste
{
    internal static readonly EtapaProcesso EtapaDoEnem = Etapa("NOTA_ENEM", doEnem: true);

    internal static readonly RegraEliminacao Corte = Eliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400m));
    internal static readonly RegraEliminacao Falta = Eliminacao(new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem());

    /// <summary>A avaliação cuja classificação vem de fora do sistema.</summary>
    internal static readonly AvaliacaoDeclarada Importada = Avaliacao(ApoioDaConfiguracaoClassificacao.DeclaracaoImportada(), []);

    internal static DeclaracaoDaClassificacao Declaracao => ApoioDaConfiguracaoClassificacao.DeclaracaoEnemLocal() with { EscalaNotaFinal = 1000m };

    /// <summary>A avaliação com a etapa do ENEM, o desempate por área e por idade e as eliminações dadas.</summary>
    internal static AvaliacaoDeclarada Avaliacao(params RegraEliminacao[] eliminacoes) =>
        Avaliacao(Declaracao with { RegrasEliminacao = eliminacoes }, [EtapaDoEnem], CandidatosDeTeste.PorAreas(), CandidatosDeTeste.PorIdade());

    internal static AvaliacaoDeclarada Avaliacao(DeclaracaoDaClassificacao declaracao, EtapaProcesso[] etapas, params CriterioDesempate[] criterios) =>
        new(etapas, criterios, ConfiguracaoClassificacao.Criar(declaracao).Value!);

    /// <summary>A mesma avaliação, com a ordem de alocação que combina com o momento do remanejamento das vagas dadas.</summary>
    internal static AvaliacaoDeclarada Para(this AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas)
    {
        if (vagas.Preenchimento?.RegraDoMomento?.Codigo == OfertasDeTeste.DepoisDaSegundaOpcao.Codigo)
            avaliacao.Classificacao!.RetificarOrdemDeAlocacao(Regra(avaliacao.Classificacao.RegraOrdemAlocacao.Codigo, "v2"));
        return avaliacao;
    }

    /// <summary>As mesmas vagas, em processo que aplica o Fator de 1,15 ou o dado.</summary>
    internal static VagasDeclaradas ComFator(VagasDeclaradas vagas, ConfiguracaoDoFada? fator = null) => new(
        vagas.DistribuicaoVagas, vagas.OpcoesDeCurso, true, fator ?? AcrescimoDeTeste.Com(1.15m), null, null, vagas.Preenchimento);

    /// <summary>Vários cursos com as mesmas linhas de vagas, no processo com o número de opções dado. Com duas, a vaga só é remanejada depois da 2ª opção.</summary>
    internal static VagasDeclaradas Cursos(int? opcoes, Linha[] linhas, params Guid[] cursos) => new(
        [.. cursos.Select(curso => ApoioDasModalidadesOfertadas.Oferta(curso, [.. linhas.Select(static linha => DistribuicaoDeVagasDeTeste.Fixada(linha.Modalidade, linha.Vagas))],
            OfertaCursoDeTeste.Medicina, linhas.Sum(static linha => linha.Vagas)))],
        new(opcoes, false), false, null, null, null, OfertasDeTeste.Preenchimento(linhas, OfertasDeTeste.NaOrdemDeclarada, opcoes > 1 ? OfertasDeTeste.DepoisDaSegundaOpcao : OfertasDeTeste.NaHora));

    /// <summary>A versão publicada que declara só a avaliação, as vagas e as fases dadas.</summary>
    internal static ConfiguracaoPublicada Configuracao(AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas, params FaseCronograma[] fases) =>
        new(new(ConfiguracaoPublicadaDeTeste.Localidade, null, fases), avaliacao, vagas,
            new([], []), new([], [], [], [], [], [], null), new(null, null), null);

    /// <summary>A fase que divulga o resultado no papel dado e toma a decisão dada; sem papel, o item não é preliminar nem definitivo.</summary>
    internal static FaseCronograma FaseDoResultado(
        PapelDaPublicacaoPrevista? papel, TipoMotivoDeDecisao decisao, params BancaRequerida[] bancas) => FaseCronograma.Reidratar(
        ChaveLocal.Criar("resultado").Value!, Guid.CreateVersion7(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, CenarioDasEntradasDaClassificacao.Envio, CenarioDasEntradasDaClassificacao.Envio.AddDays(1), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", papel)], null, [decisao.Codigo()], null), bancas, null);

    internal static EtapaProcesso Etapa(string tipo, bool doEnem, string? faseCodigo = null) => EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa(Nome: "Etapa de teste", Carater: CaraterEtapa.Classificatoria,
            TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), tipo, "Etapa de teste", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: doEnem, exigeCorrecaoIndependente: false).Value!,
            Ordem: 1, FaseCodigo: faseCodigo),
        new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: doEnem ? null : 10m, PassoDoLancamento: null,
            FormaDeAvaliacao: doEnem ? null : FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;

    internal static RegraEliminacao Eliminacao(ParametrosRegraEliminacao parametros, string versao = "v1") =>
        RegraEliminacao.Criar(Regra(parametros.RegraCorrespondente().Codigo(), versao), parametros).Value!;

    /// <summary>A eliminação por zero numa área do ENEM; versão que não existe no catálogo é regra que o sistema não calcula.</summary>
    internal static RegraEliminacao ZeroNaVersao(string versao) => Eliminacao(new ParametrosEliminacaoPorZeroEmAreaDoEnem(), versao);

    internal static ReferenciaRegra Regra(string codigo, string versao = "v1") => ReferenciaRegra.De(codigo, versao, new string('a', 64));
}
