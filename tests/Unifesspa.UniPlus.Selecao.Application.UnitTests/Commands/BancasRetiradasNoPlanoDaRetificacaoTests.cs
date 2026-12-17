namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class BancasRetiradasNoPlanoDaRetificacaoTests
{
    [Fact]
    public async Task AplicarAsync_BancaAusente_RetiraOsIdsPreparados()
    {
        CenarioDoDocumentoDeRetificacaoQueRetiraBanca cenarioDoDocumento = new();
        CenarioDoCicloNovoNaConferencia cenario = cenarioDoDocumento.Ciclo;
        cenario.Processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], []))).IsSuccess.Should().BeTrue();
        FaseCronograma fase = cenarioDoDocumento.Fase;
        DocumentoDaRetificacao documento = cenarioDoDocumento.PrepararDocumento();
        Guid[] antes = fase.BancasRequeridas.Select(item => item.Id).ToArray();
        Result<DocumentoAplicado> resultado = await Servico(cenario).AplicarAsync(documento, cenario.OrigemCom().Base.VersaoVigente, cenario.Processo, new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        documento.BancasRetiradas.Select(item => item.Id).Should().ContainSingle().Which.Should().Be(cenarioDoDocumento.Banca.Id);
        antes.Except(fase.BancasRequeridas.Select(item => item.Id)).Should().BeEquivalentTo(documento.BancasRetiradas.Select(item => item.Id));
    }
    private static AplicacaoDoDocumentoDaRetificacao Servico(CenarioDoCicloNovoNaConferencia cenario)
    {
        cenario.Servicos.Comparacao = new ComparacaoComAVersaoBase(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        return cenario.Servicos.Aplicacao();
    }

}
