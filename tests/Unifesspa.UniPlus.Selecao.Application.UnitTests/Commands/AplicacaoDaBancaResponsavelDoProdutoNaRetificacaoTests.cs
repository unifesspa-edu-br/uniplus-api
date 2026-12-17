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
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AplicacaoDaBancaResponsavelDoProdutoNaRetificacaoTests
{
    [Fact]
    public async Task AplicarAsync_AssinantesDaFaseAlterados_GravaListaDoDocumento()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        FaseCronograma fase = processo.CronogramaFases.Single();
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = DocumentoComAssinantes(fase);
        Result<DocumentoAplicado> resultado = await Servico().AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        fase.Assinantes!.Codigos.Should().Equal("conta_b", "conta_a");
    }

    private static DocumentoDaRetificacao DocumentoComAssinantes(FaseCronograma fase)
    {
        FaseNoDocumento declarada = new(0, fase.Chave.Valor, new("TIPO", null), new(null, null), new([], null, null), [], null)
        { Assinantes = ["conta_b", "conta_a"] };
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), [declarada]);
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", fase.Chave.Valor,
            "assinantes/0", "/cronograma/fases/0/assinantes/0", TipoDaAlteracao.CampoAlterado)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    [Fact]
    public async Task AplicarAsync_BancaResponsavelDeProdutoSemPublicacaoAlterada_GravaNovaChave()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        FaseCronograma fase = processo.CronogramaFases.Single();
        string chave = fase.BancasRequeridas.Single(banca => banca.Tipo.Codigo == TipoDeBanca.Entrevista).Chave.Valor;
        ProdutoDaFase produto = ProdutoDaFase.Criar("RESULTADO_TESTE", PapelDaPublicacaoPrevista.Preliminar, null);
        fase.AtualizarDe(fase, [.. fase.Produtos, produto, ProdutoDaFase.Criar("RESULTADO_TESTE", PapelDaPublicacaoPrevista.Definitivo, null)]);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = Documento(fase, chave);
        Result<DocumentoAplicado> resultado = await Servico().AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        produto.BancaResponsavelChave.Should().Be(chave);
    }

    private static DocumentoDaRetificacao Documento(FaseCronograma fase, string chave)
    {
        FaseNoDocumento declarada = new(0, fase.Chave.Valor, new("TIPO", null), new(null, null),
            new([new(0, "RESULTADO_TESTE", PapelDaPublicacaoPrevista.Preliminar, chave)], null, null), [], null);
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), [declarada]);
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", fase.Chave.Valor,
            "publicacoesPrevistas/0/bancaResponsavelChave", "/cronograma/fases/0/publicacoesPrevistas/0/bancaResponsavelChave", TipoDaAlteracao.CampoAlterado)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    private static AplicacaoDoDocumentoDaRetificacao Servico()
    {
        CenarioDoRascunho cadastros = new();
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        ReinclusoesDaRetificacao reinclusoes = new(
            new ExigenciasEFormulariosJaPublicados(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()), comparacao);
        return new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados), reinclusoes, comparacao);
    }
}
