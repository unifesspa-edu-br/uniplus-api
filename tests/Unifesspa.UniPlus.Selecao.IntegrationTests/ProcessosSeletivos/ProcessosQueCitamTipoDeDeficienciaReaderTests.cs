namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDosProcessosQueCitamCadastro;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ProcessosQueCitamCadastroReaderTests;

public sealed class ProcessosQueCitamTipoDeDeficienciaReaderTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarAsync_ProcessosComDeficiencia_ContaSomenteAtivosEIdentificaPublicado()
    {
        Guid id = Guid.NewGuid();
        string publicado = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(fixture, Criar(id, publicado), publicado: true);
        await PersistirAsync(fixture, Criar(id, $"ps-{Guid.NewGuid():N}"));
        await PersistirAsync(fixture, Criar(id, $"ps-{Guid.NewGuid():N}"), excluido: true);
        await PersistirAsync(fixture, Criar(Guid.NewGuid(), $"ps-{Guid.NewGuid():N}"), publicado: true);
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.TipoDeDeficiencia, id), 1, 1, publicado);
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.TipoDeDeficiencia, Guid.NewGuid()), 0, 0);
    }

    [Fact]
    public async Task ListarAsync_DeficienciaRetirada_NaoContaProcesso()
    {
        Guid id = Guid.NewGuid();
        ProcessoSeletivo processo = Criar(id, $"ps-{Guid.NewGuid():N}");
        await PersistirAsync(fixture, processo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessoSeletivo salvo = await contexto.ProcessosSeletivos.Include(p => p.AtendimentoEspecializado)
            .ThenInclude(a => a!.TiposDeficiencia).SingleAsync(p => p.Id == processo.Id);
        salvo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!).IsSuccess.Should().BeTrue();
        await contexto.SaveChangesAsync();
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.TipoDeDeficiencia, id), 0, 0);
    }

    private static ProcessoSeletivo Criar(Guid id, string identificador)
    {
        ProcessoSeletivo processo = NovoProcesso(identificador);
        AtendimentoEspecializado atendimento = AtendimentoEspecializado.Criar(
            [CondicaoOfertada.Criar(Guid.NewGuid(), "PCD", "Pessoa com deficiência")], [],
            [DeficienciaAtendida.Criar(id, "DEFICIENCIA_FISICA", "Física")]).Value!;
        processo.DefinirAtendimentoEspecializado(atendimento).IsSuccess.Should().BeTrue();
        return processo;
    }
}
