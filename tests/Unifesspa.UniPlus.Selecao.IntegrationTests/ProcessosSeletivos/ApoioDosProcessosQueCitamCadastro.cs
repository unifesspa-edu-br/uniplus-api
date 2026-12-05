namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Readers;

internal static class ApoioDosProcessosQueCitamCadastro
{
    internal static async Task PersistirAsync(ProcessoSeletivoDbFixture fixture, ProcessoSeletivo processo, bool publicado = false, bool excluido = false)
    {
        if (excluido)
        {
            processo.MarkAsDeleted("teste", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        }

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.Add(processo);
        await contexto.SaveChangesAsync();
        await ProcessosQueCitamCadastroReaderTests.PublicarAsync(contexto, processo.Id, publicado);
    }

    internal static async Task<ProcessosQueCitamCadastro> ConsultarAsync(ProcessoSeletivoDbFixture fixture, CadastroCitadoPorProcesso cadastro, Guid id)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await new ProcessosQueCitamCadastroReader(contexto).ListarAsync(cadastro, id, 10);
    }

    internal static void Conferir(ProcessosQueCitamCadastro resultado, int publicados, int naoPublicados, params string[] nomes)
    {
        resultado.Total.Should().Be(publicados + naoPublicados);
        resultado.TotalDeJaPublicados.Should().Be(publicados);
        resultado.NaoPublicados.Should().Be(naoPublicados);
        resultado.JaPublicadosListados.Should().Equal(nomes);
    }
}
