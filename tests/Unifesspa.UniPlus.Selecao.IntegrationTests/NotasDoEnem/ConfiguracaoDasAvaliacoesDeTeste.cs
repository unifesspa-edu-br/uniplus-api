namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ConfiguracaoDasAvaliacoesDeTeste
{
    public static ConfiguracaoPublicada ParaCursos(IEnumerable<Guid> cursos, bool comEliminacao = false)
    {
        ConfiguracaoPublicada original = VersoesPublicadasDeTeste.Versao([], []);
        VagasDeclaradas vagas = new([.. cursos.Select(Distribuicao)], original.Vagas.OpcoesDeCurso, false,
            null, null, original.Vagas.AtendimentoEspecializado, null);
        return new(original.Cronograma, new AvaliacaoDeclarada([], [], Classificacao(comEliminacao)), vagas,
            original.Exigencias, original.Coleta, original.DivulgacaoETaxa, original.IdentificadorLegivel);
    }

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
