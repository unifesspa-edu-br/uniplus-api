namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDosProcessosQueCitamCadastro;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ProcessosQueCitamCadastroReaderTests;

public sealed class ProcessosQueCitamTermoDeConsentimentoReaderTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarAsync_TermoExigido_ContaSomenteProcessosNaoExcluidos()
    {
        Guid id = Guid.NewGuid();
        string publicado = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(fixture, Criar(id, publicado), publicado: true);
        await PersistirAsync(fixture, Criar(id, $"ps-{Guid.NewGuid():N}"));
        await PersistirAsync(fixture, Criar(id, $"ps-{Guid.NewGuid():N}"), excluido: true);
        await PersistirAsync(fixture, Criar(Guid.NewGuid(), $"ps-{Guid.NewGuid():N}"), publicado: true);
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.TermoDeConsentimento, id), 1, 1, publicado);
    }

    [Fact]
    public async Task ListarAsync_TermoRetirado_NaoContaProcesso()
    {
        Guid id = Guid.NewGuid();
        ProcessoSeletivo processo = Criar(id, $"ps-{Guid.NewGuid():N}");
        await PersistirAsync(fixture, processo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessoSeletivo salvo = await contexto.Set<ProcessoSeletivo>().Include(p => p.Formularios)
            .Include(p => p.TermosExigidos).SingleAsync(p => p.Id == processo.Id);
        salvo.DefinirTermos([]).IsSuccess.Should().BeTrue();
        await contexto.SaveChangesAsync();
        Conferir(await ConsultarAsync(fixture, CadastroCitadoPorProcesso.TermoDeConsentimento, id), 0, 0);
    }

    private static ProcessoSeletivo Criar(Guid id, string identificador)
    {
        ProcessoSeletivo processo = NovoProcesso(identificador);
        VersaoTermoEscolhida versao = new(id, Guid.NewGuid(), "TERMO_TESTE", 1, new ConteudoDaVersaoDoTermo("Termo", "Texto", "Lei", new string('a', 64)));
        TermoExigidoFormulario termo = TermoExigidoFormulario.Criar("TERMO_TESTE", 0, versao, null, Obrigatoriedade.Sempre).Value!;
        processo.DefinirTermos([termo]).IsSuccess.Should().BeTrue();
        return processo;
    }
}
