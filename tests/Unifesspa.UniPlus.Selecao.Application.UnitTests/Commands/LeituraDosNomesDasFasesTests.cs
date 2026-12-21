namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class LeituraDosNomesDasFasesTests
{
    [Fact]
    public async Task LerAsync_FasesCitadas_LeUmaVezEEntregaNomesPorOrigem()
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.QueDeclaraOTipoUnicoNoCronograma();
        FaseCronograma fase = processo.CronogramaFases.Single();
        ITipoFaseReader leitor = Substitute.For<ITipoFaseReader>();
        leitor.ListarVivasPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new TipoFaseView(fase.TipoFaseOrigemId, fase.Codigo, "Classificação", null, false, false, null, false, false, false, "NA_EXECUCAO")]);
        ServicosDoCongelamentoDeTeste servicos = new();
        ConferenciaDoCatalogoEDaProtecao catalogos = new(servicos.CatalogoDeDados, servicos.TiposDocumento, leitor, Substitute.For<IModalidadeReader>(), servicos.ModelosAtivos, Substitute.For<ITipoBancaReader>());

        CatalogoVivo resultado = await catalogos.LerAsync(processo, CancellationToken.None);

        resultado.NomesDasFases.Should().ContainKey(fase.TipoFaseOrigemId).WhoseValue.Should().Be("Classificação");
        await leitor.Received(1).ListarVivasPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.SequenceEqual(new[] { fase.Codigo })), Arg.Any<CancellationToken>());
    }
}
