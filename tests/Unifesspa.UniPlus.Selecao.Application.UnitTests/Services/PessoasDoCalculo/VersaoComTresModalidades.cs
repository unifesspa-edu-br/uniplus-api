namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A configuração publicada com ampla concorrência e outras duas modalidades, e as regras de eliminação do resultado de teste.</summary>
internal static class VersaoComTresModalidades
{
    private static readonly string[] OrdemDeOcupacao = ["LI_EP", "AC", "LB_Q"];

    internal static ConfiguracaoPublicada De(ConfiguracaoPublicada publicada, IReadOnlyList<Guid> cursos) => new(
        publicada.Cronograma, new(publicada.Avaliacao.Etapas, publicada.Avaliacao.CriteriosDesempate, ComEliminacoes()),
        Vagas(publicada.Vagas, [.. cursos.Select(Oferta)]), publicada.Exigencias, publicada.Coleta, publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel);

    private static VagasDeclaradas Vagas(VagasDeclaradas vagas, ConfiguracaoDistribuicaoVagas[] ofertas)
    {
        Result<PreenchimentoDasVagas> preenchimento = RegrasDoPreenchimentoDasVagas.Planejar(ofertas, RegrasDoPreenchimentoDeTeste.Personalizado(OrdemDeOcupacao));
        preenchimento.IsSuccess.Should().BeTrue(string.Join(' ', preenchimento.Errors.Select(static recusa => recusa.Error.Message)));
        return new(ofertas, vagas.OpcoesDeCurso, vagas.AplicaFada, vagas.Fada, vagas.Cascata, vagas.AtendimentoEspecializado, preenchimento.Value);
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(Guid curso)
    {
        Result<ConfiguracaoDistribuicaoVagas> oferta = ConfiguracaoDistribuicaoVagas.Criar(curso, new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 4,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo()),
            Modalidades = [Ampla(), Suplementar("LI_EP"), Suplementar("LB_Q")],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina });
        oferta.IsSuccess.Should().BeTrue(string.Join(' ', oferta.Errors.Select(static recusa => recusa.Error.Message)));
        return oferta.Value!;
    }

    private static ModalidadeSelecionada Ampla() => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(
        "AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas), 2).Value!;

    private static ModalidadeSelecionada Suplementar(string codigo) => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(
        codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal), 1).Value!;

    private static ConfiguracaoClassificacao ComEliminacoes() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo()),
        RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo()),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()),
        BaseadoEmEnem = true,
        ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
        QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
        EscalaNotaFinal = 1000m,
        RegrasEliminacao = [.. new[] { ResultadosDaClassificacaoDeTeste.Corte, ResultadosDaClassificacaoDeTeste.Falta }
            .Select(static eliminacao => RegraEliminacao.Criar(eliminacao.Regra, eliminacao.Parametros).Value!)],
    }).Value!;

    private static ReferenciaRegra Regra(string codigo) => ReferenciaRegra.De(codigo, "v1", new string('a', 64));
}
