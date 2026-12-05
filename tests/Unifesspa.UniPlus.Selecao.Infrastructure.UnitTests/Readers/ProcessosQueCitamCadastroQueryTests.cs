namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Readers;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Readers;

public sealed class ProcessosQueCitamCadastroQueryTests
{
    [Theory]
    [InlineData(CadastroCitadoPorProcesso.OfertaDeCurso)]
    [InlineData(CadastroCitadoPorProcesso.Modalidade)]
    [InlineData(CadastroCitadoPorProcesso.TipoDeDocumento)]
    [InlineData(CadastroCitadoPorProcesso.TipoDeFase)]
    [InlineData(CadastroCitadoPorProcesso.BaseLegalDoFada)]
    [InlineData(CadastroCitadoPorProcesso.ReferenciaDemografica)]
    [InlineData(CadastroCitadoPorProcesso.CondicaoDeAtendimento)]
    [InlineData(CadastroCitadoPorProcesso.RecursoDeAtendimento)]
    [InlineData(CadastroCitadoPorProcesso.Unidade)]
    [InlineData(CadastroCitadoPorProcesso.TipoDeDeficiencia)]
    [InlineData(CadastroCitadoPorProcesso.TipoDeBanca)]
    [InlineData(CadastroCitadoPorProcesso.CategoriaDeDocumento)]
    [InlineData(CadastroCitadoPorProcesso.TermoDeConsentimento)]
    public void Consultar_ParaCadaCadastro_TraduzParaSql(CadastroCitadoPorProcesso cadastro)
    {
        using Contexto contexto = new(new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=modelo-sem-banco;Database=modelo").UseSnakeCaseNamingConvention().Options);
        string sql = new ProcessosQueCitamCadastroReader(contexto).Consultar(cadastro, Guid.NewGuid()).ToQueryString();
        sql.Should().Contain("processos_seletivos");
    }

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
