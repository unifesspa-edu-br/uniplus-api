namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

public sealed class CodigosDeContratoDoCalculoDaClassificacaoTests
{
    [Fact]
    public void SituacaoDoCalculo_Valores_CodigosPublicados() =>
        Enum.GetValues<SituacaoDoCalculo>().ToDictionary(static v => v, static v => v.Codigo())
            .Should().Equal(new Dictionary<SituacaoDoCalculo, string>
            {
                [SituacaoDoCalculo.Concluido] = "CONCLUIDO",
                [SituacaoDoCalculo.InterrompidoPorEmpate] = "INTERROMPIDO_POR_EMPATE",
            });

    [Fact]
    public void SituacaoDaParticipacao_Valores_CodigosPublicados() =>
        Enum.GetValues<SituacaoDaParticipacao>().ToDictionary(static v => v, static v => v.Codigo())
            .Should().Equal(new Dictionary<SituacaoDaParticipacao, string>
            {
                [SituacaoDaParticipacao.Classificavel] = "CLASSIFICAVEL",
                [SituacaoDaParticipacao.Eliminada] = "ELIMINADA",
            });

    [Fact]
    public void SituacaoDaEdicaoComparada_Valores_CodigosPublicados() =>
        Enum.GetValues<SituacaoDaEdicaoComparada>().ToDictionary(static v => v, static v => v.Codigo())
            .Should().Equal(new Dictionary<SituacaoDaEdicaoComparada, string>
            {
                [SituacaoDaEdicaoComparada.Valida] = "VALIDA",
                [SituacaoDaEdicaoComparada.Eliminada] = "ELIMINADA",
                [SituacaoDaEdicaoComparada.SemResultado] = "SEM_RESULTADO",
            });

    [Fact]
    public void SituacaoNoCurso_Valores_CodigosERotulosPublicados() =>
        Enum.GetValues<SituacaoNoCurso>().Select(static v => (v.Codigo(), v.Rotulo())).Should().Equal(
            ("ELIMINADA", "Eliminada"),
            ("CLASSIFICADA", "Classificada"),
            ("EM_DISPUTA", "Em disputa pela última vaga"),
            ("LISTA_DE_ESPERA", "Na lista de espera"),
            ("CLASSIFICADA_EM_OUTRO_CURSO", "Classificada em outro curso"),
            ("RESULTADO_NAO_DEFINIDO", "Resultado ainda não definido"),
            ("NAO_CLASSIFICADA", "Não classificada"));

    [Fact]
    public void MotivoDaEscolhaDaEdicao_Valores_CodigosPublicados() =>
        Enum.GetValues<MotivoDaEscolhaDaEdicao>().ToDictionary(static v => v, static v => v.Codigo())
            .Should().Equal(new Dictionary<MotivoDaEscolhaDaEdicao, string>
            {
                [MotivoDaEscolhaDaEdicao.SoUmaEdicaoValida] = "SO_UMA_EDICAO_VALIDA",
                [MotivoDaEscolhaDaEdicao.MaiorNota] = "MAIOR_NOTA",
                [MotivoDaEscolhaDaEdicao.DesempatePorArea] = "DESEMPATE_POR_AREA",
                [MotivoDaEscolhaDaEdicao.EdicaoMaisRecente] = "EDICAO_MAIS_RECENTE",
            });
}
