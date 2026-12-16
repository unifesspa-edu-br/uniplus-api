namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class ConciliacaoDosItensDaBancaDaEtapaTests
{
    private static readonly TipoBancaView Tipo = new(Guid.NewGuid(), TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, []);

    [Fact]
    public async Task DefinirEtapas_RedeclaraItensDaBanca_MantemLinhaEAtualizaConteudo()
    {
        EtapaProcesso etapa = EtapaDeProvaObjetiva("Prova");
        ProcessoSeletivo processo = ProcessoComAEtapa(etapa);
        DefinicaoDasEtapas definicao = Definicao(processo);
        (await Definir(definicao, processo, etapa.Id, null, new("a", "Antigo"), new("b", "Outro"))).IsSuccess.Should().BeTrue();
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single();
        ItemDeConferencia item = identidade.ItensDeConferencia.First();
        (await Definir(definicao, processo, etapa.Id, identidade.Id, new ItemDeConferenciaInput("a", "Novo"))).IsSuccess.Should().BeTrue();
        identidade.ItensDeConferencia.Should().ContainSingle().Which.Should().BeSameAs(item);
        item.Texto.Should().Be("Novo");
    }

    private static DefinicaoDasEtapas Definicao(ProcessoSeletivo processo)
    {
        ITipoBancaReader leitor = Substitute.For<ITipoBancaReader>();
        leitor.ObterPorIdAsync(Tipo.Id, Arg.Any<CancellationToken>()).Returns(Tipo);
        return new CadastrosDeApoioDeDefinirEtapas(TiposDeBanca: leitor, Modalidades: CadastrosVivos.Modalidades()).Definicao(ReaderPadrao(), RepositorioCom(processo));
    }

    private static Task<Result> Definir(DefinicaoDasEtapas definicao, ProcessoSeletivo processo, Guid etapa, Guid? banca, params ItemDeConferenciaInput[] itens)
    {
        BancaDaEtapaInput declaracao = new(Tipo.Id, Id: banca) { ModalidadesDaConvocacao = ["AC"], ItensDeConferencia = itens };
        EtapaProcessoInput entrada = EtapaInput("Prova", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 1, etapa) with { Bancas = [declaracao] };
        return definicao.DefinirAsync(processo, new(processo.Id, [entrada]), new DateOnly(2026, 1, 1), CancellationToken.None);
    }
}
