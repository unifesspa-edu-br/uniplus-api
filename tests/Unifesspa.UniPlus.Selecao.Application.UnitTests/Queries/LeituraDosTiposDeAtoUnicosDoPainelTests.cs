namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDosTiposDeAtoUnicosDoPainelTests
{
    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 17)]
    public async Task LerAsync_FusoInstitucionalOuUtc_ConsultaNoDiaCivilEIncluiAtosCriadores(bool comFuso, int dia)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de seleção");
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IAtoDoProcessoRepository atos = Substitute.For<IAtoDoProcessoRepository>();
        ITipoAtoPublicadoReader catalogo = Substitute.For<ITipoAtoPublicadoReader>();
        Guid ato = Guid.NewGuid();
        processos.ObterAtosCriadoresAsync(processo.Id, Arg.Any<CancellationToken>()).Returns([ato]);
        atos.ListarTiposDosAtosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(["ATO_FICTICIO"]);
        FakeTimeProvider relogio = new(new DateTimeOffset(2026, 10, 17, 2, 30, 0, TimeSpan.Zero));
        TimeZoneInfo? fuso = comFuso ? TimeZoneInfo.CreateCustomTimeZone("institucional", TimeSpan.FromHours(-3), "institucional", "institucional") : null;
        await new LeituraDosTiposDeAtoUnicosDoPainel(processos, new ResolucaoDosTiposDeAtoUnicos(catalogo, atos), relogio)
            .LerAsync(processo, fuso, new Dictionary<string, Application.Abstractions.TipoDeAtoCongelado>(StringComparer.Ordinal), CancellationToken.None);
        await atos.Received(1).ListarTiposDosAtosAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(ato)), Arg.Any<CancellationToken>());
        await catalogo.Received(1).ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), new DateOnly(2026, 10, dia), Arg.Any<CancellationToken>());
    }
}
