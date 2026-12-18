namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ErrosDaApuracaoDaHomologacaoTests
{
    [Fact]
    public void Mapeamentos_NumeroNaoConsultavel_DevolveCodigoStatusETitulo()
    {
        DomainErrorMapping mapeamento = ErrosDaApuracaoDaHomologacao.Mapeamentos().Single(par => par.Key == ApuracaoDaHomologacaoErrorCodes.NumeroNaoConsultavel).Value;
        mapeamento.Status.Should().Be(422);
        mapeamento.Code.Should().Be("uniplus.selecao.apuracao_da_homologacao.numero_nao_consultavel");
        mapeamento.Title.Should().Be("Consulta por número de inscrição não permitida");
    }
}
