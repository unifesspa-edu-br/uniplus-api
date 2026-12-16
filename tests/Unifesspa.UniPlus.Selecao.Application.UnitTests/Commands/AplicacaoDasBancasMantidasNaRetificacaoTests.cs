namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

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

public sealed class AplicacaoDasBancasMantidasNaRetificacaoTests
{
    [Fact]
    public async Task AplicarAsync_RegraRemovidaDaBancaMantida_AplicaETraduzAPosicao()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        FaseCronograma fase = processo.CronogramaFases.Single();
        BancaRequerida banca = fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.Entrevista);
        DocumentoDaRetificacao documento = Documento(fase, banca);
        Result<DocumentoAplicado> resultado = await Servico().AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        banca.RegraDeDeliberacao.Should().BeNull();
        int posicao = fase.BancasRequeridas.ToList().FindIndex(b => b.Id == banca.Id);
        PonteiroNoDocumento.Converter($"fases[0].bancasRequeridas[{posicao}]", resultado.Value!.Origem)
            .Should().Be("/cronograma/fases/0/bancasRequeridas/3");
    }

    private static DocumentoDaRetificacao Documento(FaseCronograma fase, BancaRequerida banca)
    {
        FaseNoDocumento declarada = new(0, fase.Chave.Valor, new("TIPO", null), new(null, null), new([], null, null),
            [new BancaNoDocumento(3, banca.Chave.Valor, "TIPO", [], null)], null);
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), [declarada]);
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", fase.Chave.Valor,
            $"bancasRequeridas/{banca.Chave.Valor}/regraDeDeliberacao", "/exemplo", TipoDaAlteracao.CampoAlterado)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    private static AplicacaoDoDocumentoDaRetificacao Servico()
    {
        CenarioDoRascunho cadastros = new();
        LeituraDasExigenciasDaRetificacao exigencias = new(cadastros.CadastrosCitados,
            new ExigenciasJaPublicadas(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()),
            new ComparacaoComAVersaoBase(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio()));
        return new(exigencias, new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados));
    }
}
