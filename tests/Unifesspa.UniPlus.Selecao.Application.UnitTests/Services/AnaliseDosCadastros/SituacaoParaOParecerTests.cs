namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class SituacaoParaOParecerTests
{
    private static readonly DateOnly PrimeiroDia = new(2027, 2, 10);
    private static readonly DomainError ConfiguracaoMudou = new("Teste.ConfiguracaoMudou", "A configuração mudou.");
    private static readonly DomainError Cancelada = new("Teste.InscricaoCancelada", "A inscrição foi cancelada.");

    [Fact(DisplayName = "Na votação, as recusas da chamada vêm antes da falta de envio, e a inscrição cancelada vem por último")]
    public void JuntasComAInscricaoCancelada_NaVotacao_MantemAOrdemDeTodasAsRecusas()
    {
        SituacaoParaOParecer situacao = new(new(ConfiguracaoMudou, ResultadoPublicado: true),
            new(PrimeiroDia, PrimeiroDia.AddDays(-1)));

        FieldError[] recusas = SituacaoParaOParecer.JuntasComAInscricaoCancelada(
            situacao.RecusasNaVotacao(enviouNestaConvocacao: false), Cancelada);

        recusas.Select(static recusa => recusa.Error.Code).Should().Equal(
            ConfiguracaoMudou.Code,
            AvaliacaoDaConvocacaoErrors.ResultadoPublicado().Code,
            AvaliacaoDaConvocacaoErrors.EnvioEmAndamento(PrimeiroDia).Code,
            AvaliacaoDaConvocacaoErrors.SemEnvio().Code,
            Cancelada.Code);
        recusas.Should().OnlyContain(static recusa => recusa.Field == null);
    }

    [Fact(DisplayName = "Sem recusa pela situação e com a inscrição não cancelada, não há recusa")]
    public void JuntasComAInscricaoCancelada_SemRecusa_Vazio() =>
        SituacaoParaOParecer.JuntasComAInscricaoCancelada([], cancelada: null).Should().BeEmpty();
}
