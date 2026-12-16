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
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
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

    [Fact]
    public async Task AplicarAsync_FormularioNovoEExigencias_ConservaPonteirosDasRecusas()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        FormularioProcesso mantido = processo.Declaracao().Coleta.Formularios.Single();
        string fase = processo.CronogramaFases.Single().Chave.Valor;
        DeclararFormularios(processo);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = DocumentoComFormularioNovo(mantido, fase);
        Result<DocumentoAplicado> resultado = await Servico(CadastrosParaFase()).AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain([
            "/formularios/2/itens/3/codigoDoDado", "/formularios/2/termos/4/termoCodigo"]);
    }

    [Fact]
    public async Task AplicarAoProcessoAsync_ItemAdotadoEmFormularioNovo_ApontaPosicaoEnviadaNaConferencia()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        FormularioProcesso mantido = processo.Declaracao().Coleta.Formularios.Single();
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = DocumentoComPaginaNova(mantido, processo.CronogramaFases.Single().Chave.Valor);
        BaseDaRetificacao baseDaRetificacao = new(versao, PrecondicaoIfMatch.Curinga, "Correção", CodecsDeTeste.QueReidrataSemTiposDeAto().Reidratar(versao));
        OrigemDoCongelamento origem = new RetificacaoPeloDocumento(baseDaRetificacao, documento);
        Result<OrigemDoCongelamento> aplicada = await origem.AplicarAoProcessoAsync(Servico(CadastrosComDado()), processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        aplicada.IsSuccess.Should().BeTrue(aplicada.Error?.Message);
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        aplicada.Value!.OrigemDasCausas(configuracao).PartesRecusadas.Should().Contain(p => p.Causa.Field!.StartsWith("/formularios/1", StringComparison.Ordinal));
        ConferirPonteiroDoItem(processo, configuracao, aplicada.Value);
    }

    private static void ConferirPonteiroDoItem(ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, OrigemDoCongelamento origem)
    {
        configuracao.Coleta.Formularios.Select(f => f.Codigo.Valor).Should().Contain("ZZZ_NOVO");
        Result conferencia = ConferenciaDeColetabilidadeDeDados.Conferir(processo, new Dictionary<string, DadoCandidatoView>());
        ConferenciaDaConfiguracaoAoCongelar.NoDocumento(conferencia.Errors, configuracao, origem)
            .Should().Contain(erro => erro.Field == "/formularios/2/itens/0/codigoDoDado" && erro.Error.Code == ConferenciaDeColetabilidadeDeDados.DadoColetadoNaoMaisDeclarado);
    }

    private static DocumentoDaRetificacao DocumentoComPaginaNova(FormularioProcesso mantido, string fase)
    {
        JsonObject enviado = new()
        {
            ["formularios"] = new JsonArray(
                new JsonObject { ["codigo"] = mantido.Codigo.Valor, ["faseChave"] = fase },
                new JsonObject { ["codigo"] = "RETIRADO", ["faseChave"] = "fase_inexistente" },
                FormularioNovo(fase)),
        };
        DeclaracoesDoDocumento declaracoes = DeclaracoesDoDocumentoLidas.De(enviado);
        return new(new([new("/formularios", "ZZZ_NOVO", null, "/formularios/2", TipoDaAlteracao.ParteIncluida)]),
            new([], []), declaracoes, enviado, new Dictionary<object, int>(ReferenceEqualityComparer.Instance) { [mantido.Paginas[0]] = 0 });
    }

    private static JsonObject FormularioNovo(string fase) => new()
    {
        ["codigo"] = "ZZZ_NOVO",
        ["faseChave"] = fase,
        ["obrigatorio"] = true,
        ["titulo"] = "Novo",
        ["paginas"] = PaginasDoFormularioNovo(),
        ["itens"] = new JsonArray(ItemDoFormularioNovo()),
    };

    private static JsonArray PaginasDoFormularioNovo() => new(
        new JsonObject { ["codigo"] = "DADOS", ["tipo"] = "SECAO", ["titulo"] = "Dados" },
        new JsonObject { ["codigo"] = "REVISAO", ["tipo"] = "BLOCO", ["bloco"] = "REVISAO_E_ACEITE", ["titulo"] = "Revisão" });

    private static JsonObject ItemDoFormularioNovo() => new()
    {
        ["codigoDoDado"] = DadoCitadoDeTeste.Dado,
        ["paginaCodigo"] = "DADOS",
        ["ordem"] = 1,
        ["rotulo"] = "Tem renda?",
        ["obrigatoriedade"] = new JsonObject { ["tipo"] = "SEMPRE" },
    };

    private static void DeclararFormularios(ProcessoSeletivo processo)
    {
        foreach (string codigo in new[] { "AAA", "MMM", "ZZZ" })
        {
            FormularioDeclarado declarado = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, false);
            processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        }
    }

    private static DocumentoDaRetificacao DocumentoComFormularioNovo(FormularioProcesso mantido, string fase)
    {
        Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento.FormularioNoDocumento novo = FormularioNovoNoDocumento(fase);
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), [])
        { Formularios = [new(0, "AAA", fase), new(1, mantido.Codigo.Valor, fase), novo, new(3, "ZZZ", fase)], Exigencias = new([], []) };
        AlteracoesDoDocumento alteracoes = new([
            new("/formularios", "NOVO", null, "/formularios/2", TipoDaAlteracao.ParteIncluida),
            new("/documentosExigidos", null, "campo", "/documentosExigidos", TipoDaAlteracao.CampoAlterado)]);
        JsonObject enviado = new() { ["formularios"] = new JsonArray(new JsonObject { ["codigo"] = mantido.Codigo.Valor }, new JsonObject { ["codigo"] = "NOVO" }), ["documentosExigidos"] = new JsonObject() };
        return new(alteracoes, new([], []), declaracoes, enviado);
    }

    private static Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento.FormularioNoDocumento FormularioNovoNoDocumento(string fase) => new(2, "NOVO", fase)
    {
        Obrigatorio = true,
        Titulo = "Novo",
        Paginas = [new(0, "DADOS", "SECAO") { Titulo = "Dados" }, new(1, "REVISAO", "BLOCO") { Bloco = "REVISAO_E_ACEITE", Titulo = "Revisão" }],
        Itens = [new(3, "DADO_AUSENTE", "DADOS", "1")],
        Termos = [new(4, "ACEITE", "TERMO_AUSENTE", "1")],
    };

    private static CenarioDoRascunho CadastrosParaFase()
    {
        CenarioDoRascunho cadastros = new();
        cadastros.Esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        cadastros.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, false, false, null, false, false, false, "NO_EDITAL")]);
        return cadastros;
    }

    private static CenarioDoRascunho CadastrosComDado()
    {
        CenarioDoRascunho cadastros = CadastrosParaFase();
        cadastros.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns([DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL")]);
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
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), cadastros.Esquema);
        return new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados),
            new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(repositorio, Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
    }
}
