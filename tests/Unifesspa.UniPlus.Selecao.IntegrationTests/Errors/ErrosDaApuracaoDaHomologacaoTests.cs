namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

public sealed class ErrosDaApuracaoDaHomologacaoTests
{
    [Theory]
    [InlineData(FiltroPedidoDaApuracao.SugestaoInvalida, "filtro_de_sugestao_invalido", "Sugestão do filtro da apuração inválida")]
    [InlineData(FiltroPedidoDaApuracao.SituacaoDoParecerInvalida, "filtro_de_situacao_do_parecer_invalido", "Situação do parecer do filtro da apuração inválida")]
    public void FiltroInvalido_TemCodigoTituloEStatusDeRequisicaoInvalida(string codigo, string sufixo, string titulo)
    {
        IDomainErrorMapper mapper = MapperDoModuloDeTeste.Criar();
        mapper.TryGetMapping(codigo, out DomainErrorMapping? mapeamento).Should().BeTrue();
        mapeamento!.Status.Should().Be(StatusCodes.Status400BadRequest);
        mapeamento.Code.Should().Be("uniplus.selecao.apuracao_da_homologacao." + sufixo);
        mapeamento.Title.Should().Be(titulo);
    }
}
