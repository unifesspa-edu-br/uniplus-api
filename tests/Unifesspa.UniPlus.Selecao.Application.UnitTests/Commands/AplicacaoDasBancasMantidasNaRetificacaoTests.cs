namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AplicarAsync_ModalidadesAlteradas_ConsultaCadastroUmaVez(bool comInclusao)
    {
        CenarioDoRascunho cadastros = new();
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        FaseCronograma fase = processo.CronogramaFases.Single();
        BancaRequerida banca = fase.BancasRequeridas.First();
        DocumentoDaRetificacao documento = DocumentoComModalidades(fase, banca, comInclusao);
        await Servico(cadastros).AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        await cadastros.Modalidades.Received(1).ListarVivosPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.Contains("AC")), Arg.Any<CancellationToken>());
        if (comInclusao) await cadastros.TiposFase.Received(1).ListarVivasPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AplicarAsync_ModalidadesValidasEmBancaMantida_AplicaDeclaracao()
    {
        CenarioDoRascunho cadastros = new();
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cadastros, [CadastrosVivos.Modalidade("AC")]);
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        FaseCronograma fase = processo.CronogramaFases.Single();
        BancaRequerida banca = fase.BancasRequeridas.First();
        Result<DocumentoAplicado> resultado = await Servico(cadastros).AplicarAsync(DocumentoComModalidades(fase, banca, false), versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        processo.IdentidadesDasBancas.Single(identidade => identidade.Id == banca.Id).ModalidadesDaConvocacao.Select(modalidade => modalidade.Codigo).Should().Equal("AC");
    }

    [Fact]
    public async Task AplicarAsync_SemMudancaDeModalidades_NaoConsultaCadastro()
    {
        CenarioDoRascunho cadastros = new();
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        FaseCronograma fase = processo.CronogramaFases.Single();
        await Servico(cadastros).AplicarAsync(Documento(fase, fase.BancasRequeridas.First()), versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        await cadastros.Modalidades.DidNotReceiveWithAnyArgs().ListarVivosPorCodigosAsync(default!, default);
    }

    [Fact]
    public async Task AplicarAsync_CadastroDeModalidadesIndisponivel_PropagaFalha()
    {
        CenarioDoRascunho cadastros = new();
        cadastros.Modalidades.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            Task.FromException<IReadOnlyList<ModalidadeView>>(new InvalidOperationException("Cadastro indisponível")));
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo seletivo", [BancasDeTeste.DaFase(TipoDeBanca.Entrevista)], out _);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        FaseCronograma fase = processo.CronogramaFases.Single();
        DocumentoDaRetificacao documento = DocumentoComModalidades(fase, fase.BancasRequeridas.First(), false);
        Func<Task> aplicar = async () => await Servico(cadastros).AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        await aplicar.Should().ThrowAsync<InvalidOperationException>().WithMessage("Cadastro indisponível");
    }

    private static DocumentoDaRetificacao DocumentoComModalidades(FaseCronograma fase, BancaRequerida banca, bool comInclusao)
    {
        DocumentoDaRetificacao documento = Documento(fase, banca);
        BancaNoDocumento declarada = documento.Declaracoes.Fases.Single().Bancas.Single() with { ModalidadesDaConvocacao = ["AC"] };
        FaseNoDocumento faseDeclarada = documento.Declaracoes.Fases.Single() with { Bancas = [declarada] };
        AlteracoesDoDocumento.Alteracao alteracao = new("/cronograma/fases", fase.Chave.Valor,
            $"bancasRequeridas/{banca.Chave.Valor}/modalidadesDaConvocacao", "/modalidadesDaConvocacao", TipoDaAlteracao.CampoAlterado);
        AlteracoesDoDocumento.Alteracao inclusao = new("/cronograma/fases", "nova", null, "/cronograma/fases/1", TipoDaAlteracao.ParteIncluida);
        FaseNoDocumento nova = new(1, "nova", new("TIPO_NOVO", null), new(null, null), new([], null, null), [], null);
        return documento with { Declaracoes = documento.Declaracoes with { Fases = comInclusao ? [faseDeclarada, nova] : [faseDeclarada] }, Alteracoes = new(comInclusao ? [alteracao, inclusao] : [alteracao]) };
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

    private static AplicacaoDoDocumentoDaRetificacao Servico() => Servico(new CenarioDoRascunho());

    private static AplicacaoDoDocumentoDaRetificacao Servico(CenarioDoRascunho cadastros)
    {
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        ReinclusoesDaRetificacao reinclusoes = new(
            new ExigenciasEFormulariosJaPublicados(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()), comparacao);
        return new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados), reinclusoes, comparacao);
    }
}
