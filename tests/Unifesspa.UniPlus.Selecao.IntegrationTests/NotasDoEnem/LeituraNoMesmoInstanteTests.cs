namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

/// <summary>Duas leituras da conferência do cálculo, com uma inscrição cancelada entre elas, no Postgres real.</summary>
[Trait("Category", "Integration")]
public sealed class LeituraNoMesmoInstanteTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "A inscrição cancelada entre as duas leituras continua nas duas, e some na consulta seguinte")]
    public async Task LerAsync_CanceladaEntreAsLeituras_ContinuaNasDuas()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(
            fixture, new(escopo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        LeituraNoMesmoInstante leitura = new(contexto);

        (Guid[] participantes, Guid[] comRetorno) = await leitura.LerAsync(
            cancelamento => LerCancelandoNoMeioAsync(contexto, escopo, inscricao, cancelamento), CancellationToken.None);

        participantes.Should().Equal(inscricao);
        comRetorno.Should().Equal(inscricao);
        (await new LeitorDasInscricoesParticipantes(contexto).LerAsync(escopo.ProcessoId)).Should().BeEmpty();
    }

    private async Task<(Guid[] Participantes, Guid[] ComRetorno)> LerCancelandoNoMeioAsync(
        UniPlusDbContext contexto, Escopo escopo, Guid inscricao, CancellationToken cancelamento)
    {
        IReadOnlyList<InscricaoParticipante> participantes = await new LeitorDasInscricoesParticipantes(contexto).LerAsync(escopo.ProcessoId, cancelamento);
        await using (UniPlusDbContext outro = fixture.CreateDbContext())
            (await outro.Inscricoes.Where(i => i.Id == inscricao)
                .ExecuteUpdateAsync(static s => s.SetProperty(static i => i.Situacao, SituacaoInscricao.Cancelada), cancelamento)).Should().Be(1);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> retornos = await new LeitorDaEvidenciaDoRetornoDoInep(contexto, new LeitorDasEdicoesDoEnem(contexto))
            .LerAsync(new(escopo.ProcessoId, escopo.EtapaId, ApoioDaEvidenciaDoInepDeTeste.Periodo, ApoioDaEvidenciaDoInepDeTeste.Encerramento.AddDays(1), [Edicao]), cancelamento);
        return ([.. participantes.Select(static p => p.Id)], [.. retornos.Select(static r => r.InscricaoId)]);
    }
}
