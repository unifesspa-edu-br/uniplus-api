namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;
using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AplicacaoDosFormulariosDaRetificacaoTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AplicarAsync_ComOuSemExigenciasOuInclusao_AplicaFormularioEOrigem(int caminho)
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        FormularioProcesso formulario = processo.Declaracao().Coleta.Formularios.Single();
        bool obrigatorio = !formulario.Obrigatorio;
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        CenarioDoRascunho cadastros = CadastrosParaFase();
        DocumentoDaRetificacao documento = Documento(formulario, obrigatorio, caminho);
        Result<DocumentoAplicado> resultado = await Servico(cadastros).AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Declaracao().Coleta.Formularios.Single().Should().BeSameAs(formulario);
        formulario.Obrigatorio.Should().Be(obrigatorio);
        resultado.Value!.Origem.PosicaoDeOrigem("formularios", 0).Should().Be(4);
        if (caminho == 2) processo.CronogramaFases.Should().Contain(f => f.Chave.Valor == "nova_fase");
    }

    private static CenarioDoRascunho CadastrosParaFase()
    {
        CenarioDoRascunho cadastros = new();
        cadastros.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, false, false, null, false, false, false, "NO_EDITAL")]);
        return cadastros;
    }

    private static DocumentoDaRetificacao Documento(FormularioProcesso formulario, bool obrigatorio, int caminho)
    {
        FaseNoDocumento[] fases = caminho == 2 ? [new(3, "nova_fase", new("NOVA", "CEPS"), new(null, null), new([], null, null), [], null)] : [];
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), fases)
        { Formularios = [new(4, formulario.Codigo.Valor, null) { Obrigatorio = obrigatorio }], Exigencias = new([], []) };
        List<AlteracoesDoDocumento.Alteracao> alteracoes = [new("/formularios", formulario.Codigo.Valor, "obrigatorio", "/formularios/4/obrigatorio", TipoDaAlteracao.CampoAlterado)];
        if (caminho == 1) alteracoes.Add(new("/documentosExigidos", null, "campo", "/documentosExigidos", TipoDaAlteracao.CampoAlterado));
        if (caminho == 2) alteracoes.Add(new("/cronograma/fases", "nova_fase", null, "/cronograma/fases/3", TipoDaAlteracao.ParteIncluida));
        return new(new(alteracoes), new([], []), declaracoes, new JsonObject());
    }

    private static AplicacaoDoDocumentoDaRetificacao Servico(CenarioDoRascunho cadastros)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        return new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados),
            new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(repositorio, Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
    }
}
