namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OrdemDosFormulariosNaOrigemDoCongelamentoTests
{
    [Fact]
    public void PrimeiraPublicacao_SemOrdemDeclarada_DevolveNulo() =>
        new PrimeiraPublicacao().OrdemDosFormularios(PublicacaoDeTeste.NovoProcessoConforme()).Should().BeNull();

    [Fact]
    public async Task Rascunho_FormulariosEmOrdemNaoOrdinal_DevolveOrdemDoDocumento()
    {
        CenarioDoRascunho cenario = new();
        cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, false, false, false, "NO_EDITAL")]);
        string documento = $$"""{"identificacao":{"nome":"Processo de Teste","unidadeAdministradoraCodigo":"CEPS"},"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"INSCRICAO","unidadeResponsavelCodigo":"CEPS"}]},"formularios":[{{Formulario("ZZZ")}},{{Formulario("AAA")}}]}""";
        Result<ConfiguracaoLida> lida = await cenario.Leitura.LerAsync(JsonNode.Parse(documento)!.AsObject(), VersaoConfiguracao.NumeroDaAbertura, CancellationToken.None);
        lida.IsSuccess.Should().BeTrue(lida.Error?.Message);
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), CenarioDoRascunho.Ceps.Id, lida.Value!.Configuracao);
        PrimeiraPublicacaoDoRascunho origem = new(new(PublicacaoDeTeste.Agora, new DateOnly(2026, 1, 1)), lida.Value.Configuracao.Origem, lida.Value.MotivosEscolhidos, lida.Value.Configuracao.Coleta.OpcoesDosDados);

        processo.Formularios.Select(f => f.Codigo.Valor).Should().Equal("AAA", "ZZZ");
        origem.OrdemDosFormularios(processo).Select(c => c.Valor).Should().Equal("ZZZ", "AAA");
    }

    [Fact]
    public async Task Retificacao_SoDePrazo_PreservaOrdemDoDocumento()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioPublicado();
        string anterior = $$"""{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"formularios":[{{Formulario("ZZZ")}},{{Formulario("AAA")}}]}""";
        string enviado = anterior.Replace("2026-01-31T00:00:00Z", "2026-02-01T00:00:00Z", StringComparison.Ordinal);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado, "Correção",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());

        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(anterior)!.AsObject());

        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.EntradaCanonicalizada.Should().NotBeNull();
        cenario.EntradaCanonicalizada!.OrdemDosFormularios.Should().NotBeNull();
        cenario.EntradaCanonicalizada.OrdemDosFormularios!.Select(c => c.Valor).Should().Equal("ZZZ", "AAA");
    }

    [Fact]
    public void Retificacao_ComFormularioIncluido_GravaMantidosNaOrdemENovoAoFim()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versao) = PublicacaoDeTeste.ProcessoPublicado();
        RetificacaoPeloDocumento origem = Retificacao(versao, ["ZZZ", "AAA", "AA0"], AlteracoesDoDocumento.Nenhuma);

        origem.OrdemDosFormularios(processo).Select(c => c.Valor).Should().Equal("ZZZ", "AAA", "AA0");
    }

    private static CenarioDeRetificacaoPublicada CenarioPublicado()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        processo.RemoverFormulario(FormularioDeTeste.DaInscricao(processo).Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        AdicionarFormulario(processo, "ZZZ");
        AdicionarFormulario(processo, "AAA");
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        return cenario;
    }

    private static string Formulario(string codigo) =>
        $$"""{"codigo":"{{codigo}}","faseChave":"fase","obrigatorio":{{(codigo == "ZZZ" ? "true" : "false")}},"titulo":"Formulário","paginas":[{"codigo":"DADOS","tipo":"SECAO","titulo":"Dados"},{"codigo":"REVISAO","tipo":"BLOCO","bloco":"REVISAO_E_ACEITE","titulo":"Revisão"}],"itens":[]}""";

    [Fact]
    public void Retificacao_CodigoInvalido_LancaFalhaInterna()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versao) = PublicacaoDeTeste.ProcessoPublicado();
        RetificacaoPeloDocumento origem = Retificacao(versao, ["ZZZ", ""], AlteracoesDoDocumento.Nenhuma);

        Action ler = () => origem.OrdemDosFormularios(processo);
        ler.Should().Throw<InvalidOperationException>().WithMessage("O documento aprovado da retificação traz formulário sem código válido.");
    }

    private static RetificacaoPeloDocumento Retificacao(VersaoConfiguracao versao, string[] codigos, AlteracoesDoDocumento alteracoes)
    {
        JsonObject enviado = new() { ["formularios"] = new JsonArray([.. codigos.Select(c => (JsonNode)new JsonObject { ["codigo"] = c })]) };
        DocumentoDaRetificacao documento = new(alteracoes, new([], []), DeclaracoesDoDocumentoLidas.De(enviado), enviado);
        BaseDaRetificacao baseDaRetificacao = new(versao, PrecondicaoIfMatch.Curinga, "Correção", CodecsDeTeste.QueReidrataSemTiposDeAto().Reidratar(versao));
        return new(baseDaRetificacao, documento);
    }

    private static void AdicionarFormulario(ProcessoSeletivo processo, string codigo)
    {
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, codigo == "ZZZ");
        processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
    }
}
