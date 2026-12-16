namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AplicacaoDaRetiradaDasBancasTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AplicarAsync_BancaOmitida_RetiraDeclaracaoEPreservaAsDemais(bool naEtapa)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        BancaDaEtapa bancaDaEtapa = BancaDaEtapa.Criar(ChaveLocal.Criar("banca_etapa").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), BancasDeTeste.Regra());
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        PrepararBancaDaEtapa(processo, bancaDaEtapa);
        FaseCronograma fase = processo.CronogramaFases.Single();
        EtapaProcesso etapa = processo.Etapas.Single();
        Guid retirada = naEtapa ? bancaDaEtapa.Id : fase.BancasRequeridas.Single(banca => banca.Tipo.Codigo == TipoDeBanca.Entrevista).Id;
        Guid[] mantidas = fase.BancasRequeridas.Where(banca => banca.Id != retirada).Select(banca => banca.Id).ToArray();
        Result<DocumentoAplicado> resultado = await Servico().AplicarAsync(Documento(fase, etapa, naEtapa, retirada), versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        fase.BancasRequeridas.Select(banca => banca.Id).Should().BeEquivalentTo(mantidas);
        etapa.Bancas.Select(banca => banca.Id).Should().BeEquivalentTo(naEtapa ? [] : new[] { bancaDaEtapa.Id });
    }

    private static void PrepararBancaDaEtapa(ProcessoSeletivo processo, BancaDaEtapa banca)
    {
        processo.Etapas.Single().IncluirBancas([banca]);
        processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], []))).IsSuccess.Should().BeTrue();
    }

    private static DocumentoDaRetificacao Documento(FaseCronograma fase, EtapaProcesso etapa, bool naEtapa, Guid retirada)
    {
        BancaNoDocumento[] bancas = [.. fase.BancasRequeridas.Where(banca => banca.Id != retirada).Select((banca, indice) => new BancaNoDocumento(indice, banca.Chave.Valor, "TIPO", [], null))];
        FaseNoDocumento faseDeclarada = new(0, fase.Chave.Valor, new("TIPO", null), new(null, null), new([], null, null), bancas, null);
        BancaNoDocumento[] bancasDaEtapa = [.. etapa.Bancas.Where(banca => banca.Id != retirada).Select((banca, indice) => new BancaNoDocumento(indice, banca.Chave.Valor, "TIPO", [], null))];
        EtapaNoDocumento etapaDeclarada = new(0, etapa.Chave.Valor, new("Etapa", "TIPO", fase.Chave.Valor, null, 1m, null), new(null, null, null, null, [], []), new(null, null), bancasDaEtapa);
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), [faseDeclarada]) { Etapas = [etapaDeclarada] };
        AlteracoesDoDocumento alteracoes = new([new(naEtapa ? "/etapas" : "/cronograma/fases", naEtapa ? etapa.Chave.Valor : fase.Chave.Valor,
            naEtapa ? "bancas" : "bancasRequeridas", "/bancas", TipoDaAlteracao.ParteRetirada)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    private static AplicacaoDoDocumentoDaRetificacao Servico()
    {
        CenarioDoRascunho cadastros = new();
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        return new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados),
            new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
    }
}
