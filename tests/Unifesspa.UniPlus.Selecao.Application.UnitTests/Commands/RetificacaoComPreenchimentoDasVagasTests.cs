namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class RetificacaoComPreenchimentoDasVagasTests
{
    [Fact]
    public async Task AplicarAsync_SemAlteracaoDoBloco_NaoConsultaCadastrosDasVagas()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        VersaoConfiguracao versao = Publicar(processo);
        CenarioDoRascunho cadastros = new();
        DocumentoDaRetificacao documento = Documento(new(new(null, null, null, null, null, null, null), []), false);
        Result<DocumentoAplicado> resultado = await Aplicar(cadastros, documento, versao, processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        documento.Alteracoes.MudaOPreenchimento.Should().BeFalse();
        await cadastros.Modalidades.DidNotReceiveWithAnyArgs().ListarVivosPorCodigosAsync(default!, default);
        await cadastros.Regras.DidNotReceiveWithAnyArgs().ListarPorReferenciasAsync(default!, default);
        PreenchimentoDaRetificacao.Ler(documento.Declaracoes, processo.Declaracao(), new(DateTimeOffset.UtcNow)).Preenchimento.Should().BeNull();
    }

    [Fact]
    public async Task AplicarAsync_BlocoAlterado_ConsultaModalidadesEAsTresRegras()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        VersaoConfiguracao versao = Publicar(processo);
        CenarioDoRascunho cadastros = new();
        DocumentoDaRetificacao documento = Documento(Declaracoes(), true);
        documento.Alteracoes.MudaOPreenchimento.Should().BeTrue();
        await Aplicar(cadastros, documento, versao, processo);
        await cadastros.Modalidades.Received(1).ListarVivosPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.Contains("AC") && c.Contains("PCD")), Arg.Any<CancellationToken>());
        await cadastros.Regras.Received(1).ListarPorReferenciasAsync(Arg.Is<IReadOnlyCollection<(string Codigo, string Versao)>>(c => c.Any(r => r.Codigo == "OCUPACAO" && r.Versao == "v1") && c.Any(r => r.Codigo == "QUADRO" && r.Versao == "v1") && c.Any(r => r.Codigo == "MOMENTO" && r.Versao == "v1")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AplicarAsync_RegrasAusentes_PreservaRecusasComPonteirosNaOrdem()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        VersaoConfiguracao versao = Publicar(processo);
        DocumentoDaRetificacao documento = Documento(Declaracoes(), true);
        Result<DocumentoAplicado> resultado = await Aplicar(new CenarioDoRascunho(), documento, versao, processo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().ContainInOrder(
            "/preenchimentoDasVagas/regraDeOcupacao", "/preenchimentoDasVagas/regraDoQuadroDeRemanejamento",
            "/preenchimentoDasVagas/regraDoMomentoDoRemanejamento");
    }

    [Fact]
    public async Task Retificar_InclusaoDoBloco_ConferePreenchimentoSemRecusaDoPortao()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        const string anterior = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"preenchimentoDasVagas":{"ordemDeOcupacao":["AC"]}}""";
        const string enviado = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"preenchimentoDasVagas":{"ordemDeOcupacao":["PCD"]}}""";
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado, "Correção", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(anterior)!.AsObject());
        resposta.Errors.Should().NotContain(e => e.Field!.StartsWith("/preenchimentoDasVagas", StringComparison.Ordinal) && e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        resposta.Errors.Should().Contain(e => e.Error.Code == PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static DeclaracoesDoDocumento Declaracoes() => new(new(null, null, null, null, null, null, null), [])
    {
        Vagas = new(null, []) { Preenchimento = new(new("OCUPACAO", "v1"), ["AC", "PCD"], new("QUADRO", "v1"), [new("AC", null), new("PCD", ["AC"])], new("MOMENTO", "v1")) },
    };

    private static DocumentoDaRetificacao Documento(DeclaracoesDoDocumento declaracoes, bool alterado) => new(
        new(alterado ? [new("/preenchimentoDasVagas", null, null, "/preenchimentoDasVagas", TipoDaAlteracao.CampoAlterado)] : []),
        new([], []), declaracoes, new JsonObject());

    private static Task<Result<DocumentoAplicado>> Aplicar(CenarioDoRascunho cadastros, DocumentoDaRetificacao documento, VersaoConfiguracao versao, ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), cadastros.Esquema);
        AplicacaoDoDocumentoDaRetificacao servico = new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados),
            new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(repositorio, Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
        return servico.AplicarAsync(documento, versao, processo, new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
    }
}
