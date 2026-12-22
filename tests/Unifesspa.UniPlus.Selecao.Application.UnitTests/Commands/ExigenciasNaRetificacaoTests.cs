namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ExigenciasNaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_AplicabilidadeDeExigenciaMantidaParaCondicional_RecusaSemGravar(bool comCondicao)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        DocumentoExigido original = cenario.Processo.DocumentosExigidos.Single();
        JsonObject enviado = Copia(cenario);
        Exigencias(enviado)[0]!["aplicabilidade"] = "CONDICIONAL";
        if (comCondicao)
            Exigencias(enviado)[0]!["condicoes"] = JsonNode.Parse("""[[{"codigoDoDado":"DESEJA_NOME_SOCIAL","operador":"IGUAL","valor":true}]]""");
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Should().Contain(e => e.Field == "/documentosExigidos/exigencias/0/aplicabilidade" && e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        cenario.Processo.DocumentosExigidos.Should().ContainSingle().Which.Should().BeSameAs(original);
        original.Aplicabilidade.Should().Be(Aplicabilidade.Geral);
        original.Condicoes.Should().BeEmpty();
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retificar_ExigenciaMantidaSemAlteracao_Aceita()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        DocumentoExigido original = cenario.Processo.DocumentosExigidos.Single();
        Result resultado = await cenario.RetificarAsync(Copia(cenario));
        resultado.IsSuccess.Should().BeTrue(Erros(resultado));
        cenario.Processo.DocumentosExigidos.Should().ContainSingle().Which.Should().BeSameAs(original);
    }

    [Fact]
    public async Task Retificar_IncluirExigenciaComDadoNaoColetado_RecusaNoDocumento()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.Servicos.CatalogoDeDados.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            CatalogoDoConjuntoBasico.Com([CatalogoDoConjuntoBasico.Dados[0] with { Codigo = "DADO_NAO_COLETADO" }]));
        JsonObject enviado = Copia(cenario);
        Incluir(enviado, "nova");
        Exigencias(enviado)[1]!["aplicabilidade"] = "CONDICIONAL";
        Exigencias(enviado)[1]!["condicoes"] = JsonNode.Parse("""[[{"codigoDoDado":"DADO_NAO_COLETADO","operador":"IGUAL","valor":true}]]""");
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Should().Contain(e => e.Field == "/documentosExigidos/exigencias/1/condicoes/0/0/codigoDoDado"
            && e.Error.Code == DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso);
    }

    [Fact]
    public async Task Retificar_IncluirExigenciaEmFaseAberta_Aceita()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = Copia(cenario);
        Incluir(enviado, "nova");
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.IsSuccess.Should().BeTrue(Erros(resultado));
        cenario.Processo.DocumentosExigidos.Should().HaveCount(2);
    }

    [Fact]
    public async Task Retificar_RetirarExigenciaEmFaseAberta_Aceita()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = Copia(cenario);
        Exigencias(enviado).Clear();
        Regras(enviado).Clear();
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.IsSuccess.Should().BeTrue(Erros(resultado));
        cenario.Processo.DocumentosExigidos.Should().BeEmpty();
    }

    [Fact]
    public async Task Retificar_CampoDeExigenciaMantida_RecusaNoCampo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = Copia(cenario);
        Exigencias(enviado)[0]!["obrigatorio"] = false;
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Should().Contain(e => e.Field == "/documentosExigidos/exigencias/0/obrigatorio" && e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    [Fact]
    public async Task Retificar_BaseLegalDeExigenciaMantida_RecusaNoCampo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = Copia(cenario);
        JsonArray bases = Exigencias(enviado)[0]!["basesLegais"]!.AsArray();
        bases.Add(bases[0]!.DeepClone());
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Should().Contain(e => e.Field == "/documentosExigidos/exigencias/0/basesLegais/1"
            && e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    [Fact]
    public async Task Retificar_RetirarBlocoDeDocumentos_ValeComoListasVazias()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = Copia(cenario);
        enviado.Remove("documentosExigidos");
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.IsSuccess.Should().BeTrue(Erros(resultado));
        cenario.Processo.DocumentosExigidos.Should().BeEmpty();
    }

    [Fact]
    public async Task Retificar_ExigenciasMantidasEmOutraOrdem_NaoMudaAConfiguracao()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(2);
        Guid[] gravadas = [.. cenario.Processo.DocumentosExigidos.Select(e => e.Id)];
        JsonObject enviado = Copia(cenario);
        JsonArray lista = Exigencias(enviado);
        JsonNode primeira = lista[0]!.DeepClone();
        lista.RemoveAt(0);
        lista.Add(primeira);
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.IsSuccess.Should().BeTrue(Erros(resultado));
        cenario.Processo.DocumentosExigidos.Select(e => e.Id).Should().Equal(gravadas);
    }

    [Fact]
    public async Task Retificar_SemMudancaNasExigencias_PreservaIdentidadesESemLeituras()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        Guid id = cenario.Processo.DocumentosExigidos.Single().Id;
        Guid regra = cenario.Processo.RegrasDeComprovacao.Single().Id;
        Result resultado = await cenario.RetificarAsync(Copia(cenario));
        resultado.IsSuccess.Should().BeTrue(Erros(resultado));
        cenario.Processo.DocumentosExigidos.Single().Id.Should().Be(id);
        cenario.Processo.RegrasDeComprovacao.Single().Id.Should().Be(regra);
        await cenario.Servicos.CadastrosDaRetificacao.TiposDeDocumento.DidNotReceiveWithAnyArgs().ListarVivosPorCodigosAsync(default!, default);
        await cenario.Servicos.RepositorioDasExigencias.DidNotReceiveWithAnyArgs().ObterVersoesAsync(default, default);
    }

    [Fact]
    public async Task Retificar_IncluirEmFaseConcluida_Recusa()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.ConcluirFase();
        JsonObject enviado = Copia(cenario);
        Incluir(enviado, "nova");
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.FaseConcluidaAlterada && e.Field == "/documentosExigidos/exigencias/1");
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retificar_RetirarDeFaseConcluida_Recusa()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.ConcluirFase();
        JsonObject enviado = Copia(cenario);
        Exigencias(enviado).Clear();
        Regras(enviado).Clear();
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.FaseConcluidaAlterada && e.Field == "/documentosExigidos/exigencias");
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retificar_AlterarExigenciaDeFaseConcluida_Recusa()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.ConcluirFase();
        JsonObject enviado = Copia(cenario);
        Exigencias(enviado)[0]!["obrigatorio"] = false;
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.FaseConcluidaAlterada && e.Field == "/documentosExigidos/exigencias/0/obrigatorio");
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retificar_DuasExigenciasInvalidasEAlteracaoIndependente_AcumulaRecusas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = Copia(cenario);
        Incluir(enviado, "novaa");
        Incluir(enviado, "novab");
        Exigencias(enviado)[1]!["tipoDocumentoCodigo"] = "TIPO_INEXISTENTE_A";
        Exigencias(enviado)[2]!["tipoDocumentoCodigo"] = "TIPO_INEXISTENTE_B";
        Exigencias(enviado)[0]!["obrigatorio"] = false;
        Result resultado = await cenario.RetificarAsync(enviado);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/documentosExigidos/exigencias/1/tipoDocumentoCodigo", ProcessoSeletivoErrorCodes.TipoDocumentoDoVinculoNaoEncontrado),
            ("/documentosExigidos/exigencias/2/tipoDocumentoCodigo", ProcessoSeletivoErrorCodes.TipoDocumentoDoVinculoNaoEncontrado),
            ("/documentosExigidos/exigencias/0/obrigatorio", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    private static JsonObject Copia(CenarioDasExigenciasNaRetificacao cenario) => (JsonObject)cenario.Documento.DeepClone();
    private static JsonArray Exigencias(JsonObject documento) => documento["documentosExigidos"]!["exigencias"]!.AsArray();
    private static JsonArray Regras(JsonObject documento) => documento["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray();
    private static string Erros(Result resultado) => string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}: {e.Error.Message}"));

    private static void Incluir(JsonObject documento, string chave)
    {
        JsonObject exigencia = (JsonObject)Exigencias(documento)[0]!.DeepClone();
        JsonObject regra = (JsonObject)Regras(documento)[0]!.DeepClone();
        exigencia["chave"] = chave;
        regra["exigenciaChave"] = chave;
        Exigencias(documento).Add(exigencia);
        Regras(documento).Add(regra);
    }
}
