namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ConfiguracaoDasAvaliacoesDeTeste
{
    public static ConfiguracaoPublicada ParaCursos(IEnumerable<Guid> cursos, bool comEliminacao = false, EtapaProcesso? etapa = null)
    {
        ConfiguracaoPublicada original = VersoesPublicadasDeTeste.Versao([], []);
        VagasDeclaradas vagas = new([.. cursos.Select(Distribuicao)], original.Vagas.OpcoesDeCurso, false,
            null, null, original.Vagas.AtendimentoEspecializado, null);
        return new(original.Cronograma, new AvaliacaoDeclarada(etapa is null ? [] : [etapa], [], Classificacao(comEliminacao)), vagas,
            original.Exigencias, original.Coleta, original.DivulgacaoETaxa, original.IdentificadorLegivel);
    }

    public static EtapaProcesso EtapaDoEnem() => EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa(Nome: "Nota do ENEM", Carater: CaraterEtapa.Classificatoria,
            TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!,
            Ordem: 1, FaseCodigo: null),
        new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null,
            FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;

    private static ConfiguracaoClassificacao Classificacao(bool comEliminacao) => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo()),
        RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo()),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()),
        BaseadoEmEnem = true,
        ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
        QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
        EscalaNotaFinal = 100m,
        RegrasEliminacao = comEliminacao ? [Eliminacao()] : [],
    }).Value!;

    private static RegraEliminacao Eliminacao()
    {
        ParametrosEliminacaoPorCorteEmAreaDoEnem parametros = new("REDACAO", 400m);
        return RegraEliminacao.Criar(Regra(parametros.RegraCorrespondente().Codigo()), parametros).Value!;
    }

    private static ConfiguracaoDistribuicaoVagas Distribuicao(Guid curso)
    {
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla,
            ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with
        { Descricao = "Ampla concorrência", RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;
        return ConfiguracaoDistribuicaoVagas.Criar(curso, new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 40,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo()),
            Modalidades = [modalidade],
        }, new DadosDaOfertaNoCadastro { GrupoAreaEnem = ("TECNOLOGICA", "Tecnológica"), OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
    }

    private static ReferenciaRegra Regra(string codigo) => ReferenciaRegra.De(codigo, "v1", new string('a', 64));
}
