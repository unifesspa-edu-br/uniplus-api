namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;

public sealed class HorariosOcupadosDasBancasTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarHorarios_TransferenciaDaUltimaPessoa_LiberaHorarioDeOrigem()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture, porVideoconferencia: true);
        (Guid origem, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Videoconferencia, await cenario.NovaPessoaAsync());
        (Guid destino, _) = await cenario.AgendarAsync(Videoconferencia with { Inicio = Inicio.AddHours(2), Termino = Inicio.AddHours(3) }, pessoas);
        SessaoAgendada anterior = await cenario.SessaoAsync(origem);
        SessaoAgendada atual = await cenario.SessaoAsync(destino);
        IReadOnlyList<HorarioOcupadoDaBanca> horarios = await ComandosDaAgendaNaTransacao.Repositorio(cenario.Contexto)
            .ListarHorariosOcupadosAsync(cenario.Banca.ProcessoSeletivoId, [cenario.Banca.BancaId], DateTimeOffset.UtcNow, CancellationToken.None);
        horarios.Should().ContainSingle().Which.Should().Be(new HorarioOcupadoDaBanca(cenario.Banca.BancaId, atual.IniciaEm, atual.TerminaEm));
        horarios.Should().NotContain(h => h.Inicio == anterior.IniciaEm);
    }
}
