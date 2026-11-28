namespace Unifesspa.UniPlus.Selecao.IntegrationTests.MotivosDeDecisao;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// A consulta dos motivos pelos códigos que o documento cita, contra o Postgres: a consulta por código traz o motivo desativado
/// com a situação dele, e a consulta dos vivos continua deixando-o de fora.
/// </summary>
public sealed class ConsultaDosMotivosPorCodigoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string Tipo = "ISENCAO_DA_TAXA";

    [Fact(DisplayName = "A consulta por código traz o motivo ativo e o desativado, cada um com a situação dele")]
    public async Task ListarPorCodigos_TrazOAtivoEODesativado()
    {
        (MotivoDeDecisao ativo, MotivoDeDecisao desativado) = await GravarUmAtivoEUmDesativadoAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        IReadOnlyList<MotivoDeDecisao> lidos = await new MotivoDeDecisaoRepository(contexto)
            .ListarPorCodigosAsync([(ativo.Codigo.Valor, Tipo), (desativado.Codigo.Valor, Tipo)]);

        lidos.ToDictionary(static motivo => motivo.Id, static motivo => motivo.Ativo)
            .Should().BeEquivalentTo(new Dictionary<Guid, bool> { [ativo.Id] = true, [desativado.Id] = false });
    }

    [Fact(DisplayName = "A consulta dos vivos por código continua deixando o motivo desativado de fora")]
    public async Task ListarVivosPorCodigos_NaoTrazODesativado()
    {
        (MotivoDeDecisao ativo, MotivoDeDecisao desativado) = await GravarUmAtivoEUmDesativadoAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        IReadOnlyList<MotivoDeDecisao> lidos = await new MotivoDeDecisaoRepository(contexto)
            .ListarVivosPorCodigosAsync([(ativo.Codigo.Valor, Tipo), (desativado.Codigo.Valor, Tipo)]);

        lidos.Select(static motivo => motivo.Id).Should().Equal(ativo.Id);
    }

    private async Task<(MotivoDeDecisao Ativo, MotivoDeDecisao Desativado)> GravarUmAtivoEUmDesativadoAsync()
    {
        MotivoDeDecisao ativo = Motivo();
        MotivoDeDecisao desativado = Motivo();
        desativado.Desativar().IsSuccess.Should().BeTrue();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.MotivosDeDecisao.AddRange(ativo, desativado);
        await contexto.SaveChangesAsync();

        return (ativo, desativado);
    }

    private static MotivoDeDecisao Motivo() => MotivoDeDecisao.Criar(new CamposDoMotivo(
        Tipo,
        string.Create(CultureInfo.InvariantCulture, $"CONSULTA_{Guid.NewGuid():N}").ToUpperInvariant(),
        "Descrição de teste",
        FundamentoIsencao.CadastroUnico.Codigo(),
        SentidoDoMotivo.Favoravel)).Value!;
}
