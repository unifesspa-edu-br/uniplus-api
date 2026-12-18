namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ErrosDoParecerDaInscricaoTests
{
    private static readonly IDomainErrorMapper Mapper = MapperDoModuloDeTeste.Criar();

    [Theory]
    [InlineData(ParecerDaInscricaoErrorCodes.ResultadoDaDecisaoInvalido, 422, "Resultado inválido")]
    [InlineData(ParecerDaInscricaoErrorCodes.SemInscricoes, 422, "Nenhuma inscrição informada")]
    [InlineData(ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite, 422, "Quantidade de inscrições acima do limite")]
    [InlineData(ParecerDaInscricaoErrorCodes.InscricoesRepetidas, 422, "Inscrição repetida no pedido")]
    [InlineData(ParecerDaInscricaoErrorCodes.IndeferimentoEmLote, 422, "Indeferimento de uma inscrição por vez")]
    [InlineData(ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento, 422, "Texto complementar não admitido")]
    [InlineData(ParecerDaInscricaoErrorCodes.TextoInvalido, 422, "Texto complementar inválido")]
    [InlineData(ParecerDaInscricaoErrorCodes.MotivoNaoInformado, 422, "Motivo não informado")]
    [InlineData(ParecerDaInscricaoErrorCodes.MotivoNaoAceito, 422, "Motivo não aceito nesta fase")]
    [InlineData(ParecerDaInscricaoErrorCodes.MotivoComSentidoIncompativel, 422, "Motivo incompatível com o resultado")]
    [InlineData(ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel, 422, "Inscrição indisponível")]
    [InlineData(ParecerDaInscricaoErrorCodes.DeferimentoSemSugestao, 422, "Deferimento sem sugestão favorável")]
    [InlineData(ParecerDaInscricaoErrorCodes.ParecerRepetido, 422, "Parecer já registrado")]
    [InlineData(ParecerDaInscricaoErrorCodes.ResultadoJaPublicado, 409, "Resultado já publicado")]
    [InlineData(ParecerDaInscricaoErrorCodes.FaseAnteriorNaoConcluida, 409, "Fase anterior não concluída")]
    [InlineData(AtoDaBancaErrorCodes.DesignacaoMudou, 409, "Designação da banca mudou")]
    public void Resolver_CodigoConhecido_DevolveContrato(string codigo, int status, string titulo)
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado = DomainErrorProblemDetailsFactory.Resolve(new DomainError(codigo, "detalhe"), Mapper);
        resultado.Status.Should().Be(status);
        resultado.Title.Should().Be(titulo);
        resultado.Code.Should().Be(codigo);
        resultado.Type.Should().Be(MapperDoModuloDeTeste.BaseUriDeErros + codigo);
    }

    [Fact]
    public void Resolver_ConflitoDosDadosCalculados_PermiteRepeticao()
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado = DomainErrorProblemDetailsFactory.Resolve(new DomainError("uniplus.concorrencia.conflito", "detalhe"), Mapper);
        resultado.Status.Should().Be(409);
        resultado.Title.Should().Be("Conflito de concorrência");
        resultado.RetryableConflict.Should().BeTrue();
    }
}
