namespace Unifesspa.UniPlus.Host.IntegrationTests.TiposDocumento;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeTipoDocumentoCitadoTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_tipo_documento";

    [Fact]
    public async Task Remover_CitadoPorProcesso_RetornaConflitoEPreservaTipo()
    {
        TipoDocumento tipo = await SemearTipoAsync();
        string identificador = await SemearProcessoAsync(tipo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, tipo.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_documento.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().Contain("1 processo seletivo não publicado").And.NotContain(identificador);
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/configuracao/tipos-documento/{tipo.Id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaTipo()
    {
        TipoDocumento tipo = await SemearTipoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, tipo.Id, "conta_ficticia_sem_permissao");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/configuracao/tipos-documento/{tipo.Id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/tipos-documento/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private async Task<TipoDocumento> SemearTipoAsync()
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.TiposDocumentoManter.Codigo);
        string codigo = $"DOC_{Guid.NewGuid():N}"[..14].ToUpperInvariant();
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(codigo, "Documento de teste", null, "IDENTIFICACAO", null, null, null, ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental.", HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(tipo);
        await banco.SaveChangesAsync();
        return tipo;
    }

    private async Task<string> SemearProcessoAsync(TipoDocumento tipo)
    {
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
        DefinirDocumento(processo, tipo);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(processo);
        await banco.SaveChangesAsync();
        return identificador;
    }

    private static void DefinirDocumento(ProcessoSeletivo processo, TipoDocumento tipo)
    {
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "ANALISE_DOCUMENTAL", OrigemDataFase.NaExecucao, false, false, true, false),
            new DecisoesDeCronogramaDaFase(1, null, null, new UnidadeResponsavelSnapshot(Guid.NewGuid(), "CEPS", "CEPS", "Centro")),
            new PublicacoesDaFase([], null), []).Value!;
        processo.DefinirCronogramaFases([fase], []).IsSuccess.Should().BeTrue();
        DocumentoExigido documento = DocumentoExigido.Criar(ChaveLocal.Criar("identidade").Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(tipo.Id, tipo.Codigo.Valor, tipo.Nome, "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(fase.Id, null, CodigoDoFormulario.Criar("INSCRICAO").Value!),
                new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []), new IndeferimentoDoDocumento(true, null, []),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!), null)).Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]).IsSuccess.Should().BeTrue();
    }
}
