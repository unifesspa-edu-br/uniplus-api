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

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

public sealed class DeclaracoesDeAtribuicaoNasBancasTests
{
    [Theory]
    [InlineData("QUEM_AVALIOU", "PROPRIA_BANCA", false)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", "OUTRA_BANCA_DA_ANALISE", true)]
    [InlineData("SEM_PREFERENCIA", "PROPRIA_BANCA", false)]
    public async Task DefinirFases_DeclaracoesDaBanca_ConsultaEGravacaoIntegralAsConservam(string criterio, string julgamento, bool valor)
    {
        Guid tipoId = Guid.NewGuid();
        CenarioDoCronogramaDeFases cenario = CenarioComTipoDeBanca(tipoId);
        BancaRequeridaInput banca = new(tipoId, [], null) { ModalidadesDaConvocacao = ["AC"], CriterioDeAtribuicaoDoRecurso = criterio, BancaQueJulgaORecurso = julgamento, PresidenciaPodeRedesignarAnalise = valor, PresidenciaPodeRedesignarRecurso = valor };
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { BancasRequeridas = [banca] };
        (await cenario.DefinirFasesAsync(fase)).IsSuccess.Should().BeTrue();
        FaseCronograma gravada = cenario.Processo.CronogramaFases.Single();
        BancaRequeridaDto lida = ApoioDaProjecaoDasBancas.ProjetarFase(gravada, QuantidadesDeTeste.Nenhuma).BancasRequeridas.Single();
        (lida.CriterioDeAtribuicaoDoRecurso, lida.BancaQueJulgaORecurso).Should().Be((criterio, julgamento));
        (lida.PresidenciaPodeRedesignarAnalise, lida.PresidenciaPodeRedesignarRecurso).Should().Be((valor, valor));
        BancaRequeridaInput devolvida = banca with { Id = lida.Id, CriterioDeAtribuicaoDoRecurso = lida.CriterioDeAtribuicaoDoRecurso, BancaQueJulgaORecurso = lida.BancaQueJulgaORecurso, PresidenciaPodeRedesignarAnalise = lida.PresidenciaPodeRedesignarAnalise, PresidenciaPodeRedesignarRecurso = lida.PresidenciaPodeRedesignarRecurso };
        (await cenario.DefinirFasesAsync(fase with { BancasRequeridas = [devolvida] })).IsSuccess.Should().BeTrue();
        BancaRequeridaDto relida = ApoioDaProjecaoDasBancas.ProjetarFase(cenario.Processo.CronogramaFases.Single(), QuantidadesDeTeste.Nenhuma).BancasRequeridas.Single();
        (relida.CriterioDeAtribuicaoDoRecurso, relida.BancaQueJulgaORecurso, relida.PresidenciaPodeRedesignarAnalise, relida.PresidenciaPodeRedesignarRecurso).Should().Be((criterio, julgamento, valor, valor));
    }

    private static CenarioDoCronogramaDeFases CenarioComTipoDeBanca(Guid tipoId)
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        TipoBancaView tipo = new(tipoId, TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, []);
        cenario.TipoBancaReader.ObterPorIdAsync(tipoId, Arg.Any<CancellationToken>()).Returns(tipo);
        return cenario;
    }
}
