namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

public sealed class NomeDaCategoriaNaBancaDaFaseTests
{
    [Fact]
    public async Task MontarAsync_CategoriaDoCadastro_CopiaONome()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho();
        Guid tipoId = Guid.NewGuid();
        Guid categoriaId = Guid.NewGuid();
        cenario.TipoBancaReader.ObterPorIdAsync(tipoId, Arg.Any<CancellationToken>()).Returns(Tipo(tipoId));
        cenario.CategoriaDocumentoReader.ObterPorIdAsync(categoriaId, Arg.Any<CancellationToken>())
            .Returns(new CategoriaDocumentoView(categoriaId, "RENDA", "Renda", null, 0));
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { BancasRequeridas = [new(tipoId, [categoriaId]) { ModalidadesDaConvocacao = ["AC"] }] };
        CadastrosDasFases cadastros = await CadastrosComAmplaConcorrencia(cenario);

        Result<List<BancaMontada<BancaRequerida>>> resultado = await new MontagemDasBancasDaFase(cadastros, new(), cenario.Processo).MontarAsync(fase, 0, [], CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Single().Banca.CandidatosAtendidos.Should().ContainSingle().Which.Nome.Should().Be("Renda");
    }

    private static async Task<CadastrosDasFases> CadastrosComAmplaConcorrencia(CenarioDoCronogramaDeFases cenario)
    {
        CadastrosDasFases cadastros = new(cenario.TipoFaseReader, cenario.UnidadeResponsavel, cenario.TipoBancaReader,
            cenario.CategoriaDocumentoReader, cenario.RegraCatalogoReader, cenario.DadoCandidatoReader, cenario.Modalidades);
        await cadastros.ModalidadesDaConvocacao.LerAsync([["AC"]], CancellationToken.None);
        return cadastros;
    }

    private static TipoBancaView Tipo(Guid id) => new(id, TipoDeBanca.AnaliseDocumental, "Banca", null, null,
        PapelDaBanca.AvaliaOMerito, false, false, []);
}
