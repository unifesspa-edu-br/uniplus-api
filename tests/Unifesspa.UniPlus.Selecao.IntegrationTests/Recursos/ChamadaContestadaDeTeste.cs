namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>
/// O resultado de uma chamada que a banca da etapa publicou com dois documentos não aceitos, e o recurso contra ele.
/// </summary>
internal sealed class ChamadaContestadaDeTeste : IAsyncDisposable
{
    internal const string TextoDoLaudo = "O laudo fictício não traz a assinatura.";
    internal const string TextoDoRegistro = "O registro fictício está ilegível.";

    private const string Nacionalidade = "NACIONALIDADE";

    private readonly CascadingFixture _fixture;
    private readonly ArquivosDoCadastroDeTeste _cadastros;
    private string _rota = string.Empty;
    private string _leitor = string.Empty;

    private ChamadaContestadaDeTeste(
        CascadingFixture fixture, ArquivosDoCadastroDeTeste cadastros, (DocumentoExigido Laudo, DocumentoExigido Registro) exigidos) =>
        (_fixture, _cadastros, Laudo, Registro) = (fixture, cadastros, exigidos.Laudo, exigidos.Registro);

    internal DocumentoExigido Laudo { get; }

    internal DocumentoExigido Registro { get; }

    internal Guid ArquivoDoRegistro => _cadastros.ArquivoDoOutroDocumento!.Id;

    internal CadastroComArquivos Cadastro { get; private set; } = null!;

    internal MotivoDeDecisao Motivo { get; private set; } = null!;

    /// <summary>A conta de quem deu o parecer contestado.</summary>
    internal string ContaDeQuemAvaliou => _cadastros.Leitura.Pessoa.Conta;

    private CenarioDeDesignacaoParaAutorizacao Designacoes => _cadastros.Leitura.Cenario.Designacoes;

    private UniPlusDbContext Banco => Designacoes.Contexto;

    internal static async Task<ChamadaContestadaDeTeste> CriarAsync(CascadingFixture fixture)
    {
        (DocumentoExigido Laudo, DocumentoExigido Registro) exigidos = (null!, null!);
        ArquivosDoCadastroDeTeste cadastros = await ArquivosDoCadastroDeTeste.CriarComLaudoNaConvocacaoAsync(fixture, (processo, laudo) =>
        {
            exigidos = (laudo, ExigirDoEstrangeiro(processo, laudo));
            PassosDaChamadaContestadaDeTeste.DeclararORecursoDaEtapa(processo, TipoMotivoDeDecisao.NotaDaEtapa);
            return exigidos.Registro;
        });
        ChamadaContestadaDeTeste cenario = new(fixture, cadastros, exigidos);
        await cenario.AvaliarAsync();
        await cenario.PublicarERecorrerAsync();
        return cenario;
    }

    /// <summary>A consulta do recurso por quem integra a banca de recurso.</summary>
    internal async Task<HttpResponseMessage> ConsultarAsync()
    {
        using HttpClient cliente = _fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = PassosDaChamadaContestadaDeTeste.Pedido(HttpMethod.Get, _rota, _leitor);
        return await cliente.SendAsync(pedido);
    }

    public ValueTask DisposeAsync() => _cadastros.DisposeAsync();

    private async Task AvaliarAsync()
    {
        DesignacaoNaBanca avaliador = await _cadastros.Leitura.HabilitarAsync();
        Cadastro = await _cadastros.NovoAsync(avaliador, SituacaoDoArquivoDoCandidato.Verificado);
        await _cadastros.ResponderAsync(Cadastro, Nacionalidade, "ESTRANGEIRO");
        Motivo = await PassosDaChamadaContestadaDeTeste.OferecerMotivoAsync(_cadastros, TipoMotivoDeDecisao.NotaDaEtapa);
        await PassosDaChamadaContestadaDeTeste.RegistrarParecerAsync(
            _fixture, _cadastros, Cadastro.CadastroId, [NaoAceito(Laudo, TextoDoLaudo), NaoAceito(Registro, TextoDoRegistro)]);
    }

    private object NaoAceito(DocumentoExigido exigencia, string texto) => new
    {
        itemId = ItemDaAnalise.IdentificadorDe(Cadastro.CadastroId, exigencia.Id, null),
        resultado = "NAO_ACEITO",
        motivoId = Motivo.Id,
        texto,
    };

    private async Task PublicarERecorrerAsync()
    {
        VinculosDaBanca banca = await Designacoes.BancaDeRecursoAsync();
        (JulgamentoDeRecurso julgamento, Guid ato) = await JulgamentoComRecursoNoBanco.GravarDaInscricaoAsync(
            _fixture.Factory.Services, Designacoes, Cadastro.InscricaoId, await ResultadoContestadoAsync(), banca.BancaId);
        await PassosDaChamadaContestadaDeTeste.LigarOParecerAoAtoAsync(Designacoes, Cadastro.CadastroId, ato);
        _leitor = await PassosDaChamadaContestadaDeTeste.IncluirNaBancaDeRecursoAsync(_fixture, Designacoes, banca);
        _rota = $"{PassosDaChamadaContestadaDeTeste.RotaDoJulgamento(Designacoes.ProcessoId, banca, julgamento.Id)}/conteudo";
    }

    private async Task<(DecisaoContestada, IdentidadeDoItemDoEdital)> ResultadoContestadoAsync()
    {
        Guid chamada = await Banco.EncaminhamentosDaConvocacao.AsNoTracking()
            .Where(item => item.InscricaoId == Cadastro.InscricaoId).Select(static item => item.ChamadaId).SingleAsync();
        (EtapaProcesso etapa, IdentidadeDoItemDoEdital item) = await PassosDaChamadaContestadaDeTeste.ItemComRecursoAsync(Designacoes);
        return (DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(etapa.Id), TipoMotivoDeDecisao.NotaDaEtapa, alvo: null, chamada), item);
    }

    private static DocumentoExigido ExigirDoEstrangeiro(ProcessoSeletivo processo, DocumentoExigido laudo)
    {
        CondicaoGatilho estrangeiro = CondicaoGatilho.Criar(0, Nacionalidade, Operador.Igual, JsonSerializer.SerializeToElement("ESTRANGEIRO")).Value!;
        DocumentoExigido registro = DocumentoExigidoDeTeste.Novo().NaFase(processo.CronogramaFases.Single().Id)
            .NaEtapa(processo.Etapas.Single().Id).NoFormulario(PapelDoFormularioDeTeste.Habilitacao).Condicional([estrangeiro])
            .ComTipo("REGISTRO_MIGRATORIO", "Registro migratório", "IDENTIFICACAO").ComBasesLegais([DocumentoExigidoBaseLegal.Criar(
                "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!]).Criar().Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos(
            [RegraDeComprovacao.CriarRegraDeDocumento(laudo, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(registro, 1).Value!])
            .IsSuccess.Should().BeTrue();
        return registro;
    }
}
