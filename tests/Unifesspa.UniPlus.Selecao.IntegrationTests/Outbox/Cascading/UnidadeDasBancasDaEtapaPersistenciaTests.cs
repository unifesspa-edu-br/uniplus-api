namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

/// <summary>
/// A unidade que cuida das bancas da etapa com o banco e o cadastro de unidades reais: a gravação guarda a cópia, a troca e a
/// retirada mudam as quatro colunas juntas, e a unidade que o cadastro não tem é recusada.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
[Trait("Category", "OutboxCascading")]
public sealed class UnidadeDasBancasDaEtapaPersistenciaTests
{
    private static readonly Guid ProvaObjetiva = new("019fee1e-7000-7000-8000-000000000001");

    private readonly CascadingFixture _fixture;

    public UnidadeDasBancasDaEtapaPersistenciaTests(CascadingFixture ambienteDeTeste) => _fixture = ambienteDeTeste;

    [Fact(DisplayName = "Declarar, trocar e retirar a unidade grava a cópia e depois limpa a declaração, na mesma etapa")]
    public async Task DefinirEtapas_DeclaraTrocaERetira_GravaCadaMudanca()
    {
        Guid processo = await SemearProcessoAsync();
        (await DefinirAsync(processo, null, UnidadesDeTeste.Cga.OrigemId)).IsSuccess.Should().BeTrue();
        EtapaProcesso declarada = await LerEtapaAsync(processo);
        declarada.UnidadeDasBancas.Should().Be(UnidadesDeTeste.Cga);

        (await DefinirAsync(processo, declarada.Id, UnidadesDeTeste.Ceps.OrigemId)).IsSuccess.Should().BeTrue();
        (await LerEtapaAsync(processo)).UnidadeDasBancas.Should().Be(UnidadesDeTeste.Ceps);

        (await DefinirAsync(processo, declarada.Id, null)).IsSuccess.Should().BeTrue();
        EtapaProcesso semUnidade = await LerEtapaAsync(processo);
        semUnidade.Id.Should().Be(declarada.Id);
        semUnidade.UnidadeDasBancas.Should().BeNull();
    }

    [Fact(DisplayName = "A unidade que o cadastro não tem é recusada no campo da etapa")]
    public async Task DefinirEtapas_UnidadeInexistente_Recusa()
    {
        Guid processo = await SemearProcessoAsync();

        Result resultado = await DefinirAsync(processo, null, Guid.CreateVersion7());

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("etapas[0].unidadeDasBancasId", EtapaProcessoErrorCodes.UnidadeDasBancasNaoEncontrada));
    }

    private async Task<Guid> SemearProcessoAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder
            .SemearAsync(banco, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Unidade das bancas {Guid.CreateVersion7()}" });
        return processo.Id;
    }

    private async Task<Result> DefinirAsync(Guid processo, Guid? etapa, Guid? unidade)
    {
        CondicaoPrecondicaoInput condicao = new("MODALIDADE", "IGUAL", JsonSerializer.SerializeToElement("AC"));
        EtapaProcessoInput entrada = new("Prova", CaraterEtapa.Classificatoria.Codigo(), ProvaObjetiva, 1, CondicaoDoPublico: [[condicao]], 1m, null,
            etapa, Produtos: [], Bancas: [], Recursos: [], UnidadeDasBancasId: unidade);
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync<Result>(new DefinirEtapasCommand(processo, [entrada]));
    }

    private async Task<EtapaProcesso> LerEtapaAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<EtapaProcesso>().AsNoTracking()
            .SingleAsync(etapa => etapa.ProcessoSeletivoId == processo);
    }
}
