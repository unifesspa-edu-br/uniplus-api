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
        erro.Title.Should().Be("A banca da consulta ao INEP é ambígua");
    }

    [Fact]
    public void NotaDoEnemSemBancaDeImportacao_MapeadaPara422_ComCodigoPublico()
    {
        IDomainErrorMapper mapper = MapperDoModuloDeTeste.Criar();
        bool mapeada = mapper.TryGetMapping("ProcessoSeletivo.NotaDoEnemSemBancaDeImportacao", out DomainErrorMapping? erro);
        mapeada.Should().BeTrue();
        erro!.Status.Should().Be(StatusCodes.Status422UnprocessableEntity);
        erro.Code.Should().Be("uniplus.selecao.processo_seletivo.nota_do_enem_sem_banca_de_importacao");
        erro.Title.Should().Be("A etapa da nota do ENEM não tem banca de importação das notas do INEP");
    }
}
