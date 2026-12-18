namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DublesDoCongelamentoDeTeste;

public sealed class ListaVaziaNaPublicacaoDoRascunhoTests
{
    [Theory]
    [InlineData("NENHUM_DE")]
    [InlineData("ALGUM_DE")]
    public async Task Publicar_CondicaoDoPublicoJaGravada_NaoRecusaListaVazia(string operador)
    {
        CenarioDoRascunho cenario = new();
        DocumentoComDeclaracoesAusentes.Configurar(cenario);
        cenario.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(CadastrosVivos.DadosDeModalidade()));
        RascunhoDeProcessoSeletivo rascunho = cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, Documento(operador));
        Result resposta = await Publicar(cenario, rascunho);
        resposta.Errors.Should().Contain(e => e.Error.Code == "ProcessoSeletivo.PeriodoInscricaoObrigatorioSemFaseDeColeta");
        resposta.Errors.Should().NotContain(e => e.Error.Message.Contains("Informe ao menos um valor.", StringComparison.Ordinal));
    }

    private static string Documento(string operador)
    {
        JsonObject documento = JsonNode.Parse(DocumentoComDeclaracoesAusentes.Conteudo)!.AsObject();
        documento["etapas"]![0]!["condicaoDoPublico"] = JsonNode.Parse($$"""[[{"codigoDoDado":"MODALIDADE","operador":"{{operador}}","valor":[]}]]""");
        return documento.ToJsonString();
    }

    private static async Task<Result> Publicar(CenarioDoRascunho cenario, RascunhoDeProcessoSeletivo rascunho)
    {
        ServicosDoCongelamentoDeTeste servicos = new ServicosDoCongelamentoDeTeste().ComRepositorio(cenario.Processos)
            .ComUnitOfWork(cenario.UnitOfWork).ComDocumentos(RepositorioDeDocumento(rascunho.Id));
        servicos.CatalogoDeDados.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(CadastrosVivos.DadosDeModalidade()));
        PublicarRascunhoDeProcessoSeletivoCommand comando = new(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho),
            new EditalDeclarado("001/2026", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());
        (Result resposta, _) = await PublicarRascunhoDeProcessoSeletivoCommandHandler.Handle(comando, cenario.Bloqueio,
            new LeituraDoInstanteDoComando(cenario.Relogio, new ResolvedorFusoDeTeste()), new ConfiguracaoDoRascunhoAPublicar(cenario.Leitura, cenario.UnidadesDoDocumento),
            servicos.Congelamento(), new RegistroDoProcessoDoRascunho(cenario.Processos, MotivoDeTeste.SemEscolha(), cenario.Rascunhos), CancellationToken.None);
        return resposta;
    }
}
