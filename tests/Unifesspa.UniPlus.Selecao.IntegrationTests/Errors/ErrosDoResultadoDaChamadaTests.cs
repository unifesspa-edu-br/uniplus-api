namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ErrosDoResultadoDaChamadaTests
{
    [Fact(DisplayName = "O resultado não encontrado responde 404 com o código e o título do contrato")]
    public void Resolver_NaoEncontrado_DevolveOContrato()
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado =
            DomainErrorProblemDetailsFactory.Resolve(ResultadoDaChamadaErrors.NaoEncontrado(), MapperDoModuloDeTeste.Criar());

        resultado.Status.Should().Be(404);
        resultado.Code.Should().Be("uniplus.selecao.resultado_da_chamada.nao_encontrado");
        resultado.Title.Should().Be("Resultado não encontrado");
        resultado.RetryableConflict.Should().BeFalse();
    }

    [Fact(DisplayName = "O que impede publicar responde 422, cada recusa com o código e o título do contrato")]
    public void Resolver_Impedimentos_DevolveOContrato()
    {
        DomainError[] recusas =
        [
            ResultadoDaChamadaErrors.EnvioEmAberto(DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc),
            ResultadoDaChamadaErrors.EncaminhamentoPendente(2),
            ResultadoDaChamadaErrors.AvaliacaoPendente(1),
        ];

        recusas.Select(static recusa => DomainErrorProblemDetailsFactory.Resolve(recusa, MapperDoModuloDeTeste.Criar()))
            .Select(static resolvida => (resolvida.Status, resolvida.Code, resolvida.Title))
            .Should().Equal(
                (422, "uniplus.selecao.resultado_da_chamada.envio_em_aberto", "O prazo de envio não terminou"),
                (422, "uniplus.selecao.resultado_da_chamada.encaminhamento_pendente", "Há convocados sem banca"),
                (422, "uniplus.selecao.resultado_da_chamada.avaliacao_pendente", "Faltam avaliações"));
    }
}
