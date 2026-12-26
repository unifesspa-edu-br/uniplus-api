namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class DeclaracoesDeAtribuicaoNaEtapaTests
{
    [Theory]
    [InlineData("QUEM_AVALIOU", "PROPRIA_BANCA", false)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", "OUTRA_BANCA_DA_ANALISE", true)]
    [InlineData("SEM_PREFERENCIA", "PROPRIA_BANCA", false)]
    public async Task DefinirEtapas_DeclaracoesDaBanca_ConsultaEGravacaoIntegralAsConservam(string criterio, string julgamento, bool valor)
    {
        EtapaProcesso etapa = EtapaDeProvaObjetiva("Prova");
        ProcessoSeletivo processo = ProcessoComAEtapa(etapa);
        Guid tipoId = Guid.NewGuid();
        DefinicaoDasEtapas definicao = Definicao(processo, tipoId);
        BancaDaEtapaInput banca = new(tipoId) { ModalidadesDaConvocacao = ["AC"], CriterioDeAtribuicaoDoRecurso = criterio, BancaQueJulgaORecurso = julgamento, PresidenciaPodeRedesignarAnalise = valor, PresidenciaPodeRedesignarRecurso = valor };
        EtapaProcessoInput entrada = EtapaInput("Prova", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 1, etapa.Id) with { Bancas = [banca] };
        (await definicao.DefinirAsync(processo, new(processo.Id, [entrada]), new DateOnly(2026, 1, 1), CancellationToken.None)).IsSuccess.Should().BeTrue();
        BancaDaEtapaDto lida = ApoioDaProjecaoDasBancas.ProjetarEtapa(processo.Etapas.Single()).Bancas.Single();
        (lida.CriterioDeAtribuicaoDoRecurso, lida.BancaQueJulgaORecurso, lida.PresidenciaPodeRedesignarAnalise, lida.PresidenciaPodeRedesignarRecurso).Should().Be((criterio, julgamento, valor, valor));
        BancaDaEtapaInput devolvida = banca with { Id = lida.Id, CriterioDeAtribuicaoDoRecurso = lida.CriterioDeAtribuicaoDoRecurso, BancaQueJulgaORecurso = lida.BancaQueJulgaORecurso, PresidenciaPodeRedesignarAnalise = lida.PresidenciaPodeRedesignarAnalise, PresidenciaPodeRedesignarRecurso = lida.PresidenciaPodeRedesignarRecurso };
        (await definicao.DefinirAsync(processo, new(processo.Id, [entrada with { Bancas = [devolvida] }]), new DateOnly(2026, 1, 1), CancellationToken.None)).IsSuccess.Should().BeTrue();
        BancaDaEtapaDto relida = ApoioDaProjecaoDasBancas.ProjetarEtapa(processo.Etapas.Single()).Bancas.Single();
        (relida.CriterioDeAtribuicaoDoRecurso, relida.BancaQueJulgaORecurso, relida.PresidenciaPodeRedesignarAnalise, relida.PresidenciaPodeRedesignarRecurso).Should().Be((criterio, julgamento, valor, valor));
    }

    private static DefinicaoDasEtapas Definicao(ProcessoSeletivo processo, Guid tipoId)
    {
        ITipoBancaReader tipos = Substitute.For<ITipoBancaReader>();
        tipos.ObterPorIdAsync(tipoId, Arg.Any<CancellationToken>()).Returns(new TipoBancaView(tipoId, TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, []));
        return new CadastrosDeApoioDeDefinirEtapas(TiposDeBanca: tipos, Modalidades: CadastrosVivos.Modalidades()).Definicao(ReaderPadrao(), RepositorioCom(processo));
    }
}
