namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;

using Xunit;

public sealed class ErroDaBancaDaConsultaDoInepTests
{
    [Fact]
    public void BancaAmbigua_MapeadaPara422_ComCodigoPublico()
    {
        IDomainErrorMapper mapper = MapperDoModuloDeTeste.Criar();
        bool mapeada = mapper.TryGetMapping("ProcessoSeletivo.BancaDaConsultaDoInepAmbigua", out DomainErrorMapping? erro);
        mapeada.Should().BeTrue();
        erro!.Status.Should().Be(StatusCodes.Status422UnprocessableEntity);
        erro.Code.Should().Be("uniplus.selecao.processo_seletivo.banca_da_consulta_do_inep_ambigua");
    }

    [Fact]
    public void EdicaoDoExameEmMaisDeUmaFase_MapeadaPara422_ComCodigoPublico()
    {
        IDomainErrorMapper mapper = MapperDoModuloDeTeste.Criar();
        bool mapeada = mapper.TryGetMapping("ProcessoSeletivo.EdicaoDoExameConsultadaEmMaisDeUmaFase", out DomainErrorMapping? erro);
        mapeada.Should().BeTrue();
        erro!.Status.Should().Be(StatusCodes.Status422UnprocessableEntity);
        erro.Code.Should().Be("uniplus.selecao.processo_seletivo.edicao_do_exame_consultada_em_mais_de_uma_fase");
    }
}
