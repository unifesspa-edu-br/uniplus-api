namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static AgendaPelaRotaDeTeste;

/// <summary>O registro da presença e da falta pela API: quem registra, o que fica gravado, quem o vê e em que ordem o pedido é recusado.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RegistroDePresencaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    private const string Perfil = "Análise dos convocados";
    private const string Presente = "PRESENTE";
    private const string Falta = "FALTA";

    private static readonly (string? Campo, string? Codigo)[] RecusasDeTudo =
    [
        (null, "uniplus.selecao.avaliacao.resultado_publicado"),
        (null, "uniplus.selecao.sessao_da_banca.ainda_nao_comecou"),
        ("registros[1].participacaoId", "uniplus.validacao.obrigatorio"),
        ("registros[1].situacao", "uniplus.validacao.formato"),
        ("registros[2].participacaoId", "uniplus.selecao.sessao_da_banca.participacao_mudou"),
        ("registros[0].motivoId", "uniplus.selecao.sessao_da_banca.motivo_da_falta_invalido"),
    ];

    [Theory(DisplayName = "Com o perfil da instalação, a presidência e a vice-presidência, esta sem substituir ninguém, registram, corrigem e veem o registro")]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public async Task Registrar_QuemConduz_GravaCorrigeEVe(FuncaoNaBanca funcao)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await using MotivosDaFaltaDeTeste motivos = new(agenda.Cenario, agenda.Banca);
        Guid motivo = await motivos.IncluirAsync();
        (Guid sessao, Guid participacao, Guid inscricao) = await SessaoIniciadaAsync(agenda);
        await EntrarNaBancaAsync(agenda, funcao);

        using HttpResponseMessage registrada = await RegistrarAsync(agenda, sessao, "\"1\"", Registro(participacao, Presente));
        await ConferirGravadaAsync(registrada, sessao, versao: 2);
        await ConferirPresencaAsync(agenda, inscricao);
        using HttpResponseMessage corrigida = await CorrigirAsync(agenda, sessao, "\"2\"", Registro(participacao, Falta, motivo));
        await ConferirGravadaAsync(corrigida, sessao, versao: 3);

        await ConferirFaltaCorrigidaAsync(agenda, motivo, inscricao);
        await ConferirHistoricoAsync(agenda, participacao, motivo);
    }

    [Fact(DisplayName = "A unidade e quem só integra a banca não registram, nem recebem o que a banca registrou")]
    public async Task Registrar_QuemNaoConduz_NaoGravaNemVe()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid sessao, Guid participacao, _) = await SessaoIniciadaAsync(agenda);
        string daUnidade = agenda.Conta;
        await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Presidencia);
        using HttpResponseMessage registrada = await RegistrarAsync(agenda, sessao, "\"1\"", Registro(participacao, Presente));
        registrada.StatusCode.Should().Be(HttpStatusCode.Created, await registrada.Content.ReadAsStringAsync());

        await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Integrante);
        await ConferirQueNaoGravaNemVeAsync(agenda, sessao, participacao);
        agenda.VoltarA(daUnidade);
        await ConferirQueNaoGravaNemVeAsync(agenda, sessao, participacao);
    }

    [Theory(DisplayName = "O If-Match malformado é 400, o ausente é 428 e o de outra versão é 412, sem gravar")]
    [InlineData("1", HttpStatusCode.BadRequest, "uniplus.selecao.precondicao_malformada")]
    [InlineData(null, HttpStatusCode.PreconditionRequired, "uniplus.selecao.sessao_da_banca.precondicao_requerida")]
    [InlineData("\"7\"", HttpStatusCode.PreconditionFailed, "uniplus.selecao.sessao_da_banca.precondicao_falhou")]
    public async Task Registrar_PrecondicaoRecusada_NaoGrava(string? ifMatch, HttpStatusCode status, string codigo)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid sessao, Guid participacao, _) = await SessaoIniciadaAsync(agenda);
        await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Presidencia);

        using HttpResponseMessage resposta = await RegistrarAsync(agenda, sessao, ifMatch, Registro(participacao, Presente));

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, status, codigo);
        (await RegistrosAsync(agenda, participacao)).Should().Be(0);
    }

    [Fact(DisplayName = "A sessão que não existe é 404, e a banca encerrada recusa com 409 antes de procurá-la")]
    public async Task Registrar_SessaoInexistenteOuBancaEncerrada_Recusa()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Presidencia);
        object registro = Registro(Guid.CreateVersion7(), Presente);

        using HttpResponseMessage inexistente = await RegistrarAsync(agenda, Guid.CreateVersion7(), "\"1\"", registro);
        await BancaEncerradaNaAgendaEndpointTests.EncerrarNoBancoAsync(agenda);
        using HttpResponseMessage encerrada = await RegistrarAsync(agenda, Guid.CreateVersion7(), "\"1\"", registro);

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(inexistente, HttpStatusCode.NotFound, "uniplus.selecao.sessao_da_banca.nao_encontrada");
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(encerrada, HttpStatusCode.Conflict, "uniplus.selecao.cadastro_de_bancas.banca_encerrada");
    }

    [Fact(DisplayName = "Resultado publicado, sessão que não começou e erros do pedido saem juntos, na ordem do contrato")]
    public async Task Registrar_TudoErrado_DevolveTodasAsRecusas()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid sessao, Guid participacao, _) = await SessaoMarcadaAsync(agenda);
        await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Presidencia);
        await DisputaPelaRotaDeTeste.PublicarSemChamadaAsync(fixture, agenda.Cenario.ProcessoId);

        using HttpResponseMessage resposta = await CorrigirAsync(agenda, sessao, "\"1\"",
            Registro(participacao, Falta), Registro(null, "AUSENTE"), Registro(Guid.CreateVersion7(), Presente));

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.resultado_publicado");
        (await CamposECodigosAsync(resposta)).Should().Equal(RecusasDeTudo);
        (await RegistrosAsync(agenda, participacao)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_MesmaChave_RepeteARespostaEGravaUmaVez()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid sessao, Guid participacao, _) = await SessaoIniciadaAsync(agenda);
        await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Presidencia);
        string chave = Guid.NewGuid().ToString();
        object corpo = new { registros = new[] { Registro(participacao, Presente) } };

        using HttpResponseMessage original = await agenda.GravarAsync(Caminho(sessao), corpo, "\"1\"", chave);
        using HttpResponseMessage repetida = await agenda.GravarAsync(Caminho(sessao), corpo, "\"1\"", chave);

        await ConferirGravadaAsync(original, sessao, versao: 2);
        await ConferirGravadaAsync(repetida, sessao, versao: 2);
        (await RegistrosAsync(agenda, participacao)).Should().Be(1);
    }

    [Fact(DisplayName = "Enquanto a falta vale, a unidade não remarca a pessoa, e a recusa não diz o que a banca registrou; corrigida para presença, ela é aceita com o motivo")]
    public async Task Remarcar_ComFaltaVigente_RecusaAteACorrecao()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await using MotivosDaFaltaDeTeste motivos = new(agenda.Cenario, agenda.Banca);
        Guid motivo = await motivos.IncluirAsync();
        (Guid sessao, Guid participacao, _) = await SessaoIniciadaAsync(agenda, terminada: true);
        string daUnidade = agenda.Conta;
        string daBanca = await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Presidencia);
        using HttpResponseMessage falta = await RegistrarAsync(agenda, sessao, "\"1\"", Registro(participacao, Falta, motivo));
        await ConferirGravadaAsync(falta, sessao, versao: 2);

        agenda.VoltarA(daUnidade);
        await ConferirRemarcacaoImpedidaAsync(agenda, sessao);
        agenda.VoltarA(daBanca);
        await CorrigirFaltaParaPresencaAsync(agenda, sessao, participacao);
        await ConferirRemarcacaoAceitaAsync(agenda, sessao, daUnidade);
    }

    [Fact(DisplayName = "A falta espera a tolerância que valia quando a sessão foi marcada; a presença é aceita desde o início")]
    public async Task Registrar_FaltaDentroDaTolerancia_RecusaSoAFalta()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await using MotivosDaFaltaDeTeste motivos = new(agenda.Cenario, agenda.Banca);
        Guid motivo = await motivos.IncluirAsync();
        await InformarToleranciaAsync(agenda, minutos: 30);
        (Guid sessao, Guid participacao, _) = await SessaoIniciadaAsync(agenda);
        await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Presidencia);

        using HttpResponseMessage falta = await RegistrarAsync(agenda, sessao, "\"1\"", Registro(participacao, Falta, motivo));

        await ConferirRecusaDoRegistroAsync(falta, HttpStatusCode.Conflict, "registros[0].situacao", "falta_antes_da_tolerancia");
        await ConferirAcoesDoRegistroAsync(agenda, presenca: true, falta: false);
        using HttpResponseMessage presenca = await RegistrarAsync(agenda, sessao, "\"1\"", Registro(participacao, Presente));
        await ConferirGravadaAsync(presenca, sessao, versao: 2);
    }

    [Fact(DisplayName = "A sessão antes do primeiro dia permitido não recebe registro novo, mas o que já existe é corrigido")]
    public async Task Registrar_SessaoAntesDoDiaPermitido_SoCorrige()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        (Guid sessao, Guid participacao, _) = await SessaoIniciadaAsync(agenda);
        await EntrarNaBancaAsync(agenda, FuncaoNaBanca.Presidencia);

        await ConferirRegistroNovoRecusadoAsync(agenda, sessao, participacao);
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(agenda.Cenario.Contexto, sessao);
        using HttpResponseMessage registrada = await RegistrarAsync(agenda, sessao, "\"1\"", Registro(participacao, Presente));
        await ConferirGravadaAsync(registrada, sessao, versao: 2);
        await AgendaDasBancasNoBancoDeTeste.MoverParaAntesDoDiaPermitidoAsync(agenda.Cenario.Contexto, sessao);
        await ConferirAcoesDoRegistroAsync(agenda, presenca: true, falta: true);
        await ConferirCorrecaoAceitaAsync(agenda, sessao, participacao);
    }

    [Fact]
    public async Task Resumo_MotivosDaEtapa_TrazSoOsDesfavoraveis()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await using MotivosDaFaltaDeTeste motivos = new(agenda.Cenario, agenda.Banca);
        Guid desfavoravel = await motivos.IncluirAsync();
        await motivos.IncluirAsync(SentidoDoMotivo.Favoravel);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        await agenda.NovaConvocacaoAsync();

        JsonElement chamada = (await agenda.CorpoAsync(Resumo, "resumo-das-sessoes-da-banca")).GetProperty("chamadas")[0];

        JsonElement motivo = chamada.GetProperty("motivosDaFalta").EnumerateArray().Should().ContainSingle().Subject;
        LeituraPelaRotaDeTeste.Campos(motivo).Should().Equal("id", "codigo", "descricao");
        motivo.GetProperty("id").GetGuid().Should().Be(desfavoravel);
    }

    /// <summary>A unidade marca a sessão, com uma pessoa, e continua a ser quem faz os pedidos.</summary>
    private static async Task<(Guid Sessao, Guid Participacao, Guid Inscricao)> SessaoMarcadaAsync(AgendaPelaRotaDeTeste agenda)
    {
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        Guid sessao = await agenda.AgendarAsync(convocacao.Id);
        Guid participacao = await agenda.Cenario.Contexto.ParticipantesDaSessao.AsNoTracking()
            .Where(participante => participante.SessaoId == sessao).Select(participante => participante.Id).SingleAsync();
        return (sessao, participacao, convocacao.InscricaoId);
    }

    private static async Task<(Guid Sessao, Guid Participacao, Guid Inscricao)> SessaoIniciadaAsync(AgendaPelaRotaDeTeste agenda, bool terminada = false)
    {
        (Guid sessao, Guid participacao, Guid inscricao) = await SessaoMarcadaAsync(agenda);
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(agenda.Cenario.Contexto, sessao, terminada);
        return (sessao, participacao, inscricao);
    }

    /// <summary>Outra pessoa, com o perfil de quem analisa os convocados e a função informada, passa a fazer os pedidos.</summary>
    private static async Task<string> EntrarNaBancaAsync(AgendaPelaRotaDeTeste agenda, FuncaoNaBanca funcao)
    {
        agenda.EntrarOutraPessoa();
        await agenda.ConcederPerfilAsync(Perfil);
        await agenda.DesignarAsync(funcao);
        return agenda.Conta;
    }

    // A definição é anterior à marcação da sessão, que é quando a tolerância se fixa.
    private static async Task InformarToleranciaAsync(AgendaPelaRotaDeTeste agenda, int minutos)
    {
        agenda.Cenario.Contexto.Add(DefinicaoDosParametrosDaEntrevista.Registrar(agenda.Cenario.ProcessoId, agenda.Banca.BancaId, null,
            ParametrosDaEntrevista.Conferir(30, minutos, null, null).Value!, ComandosDaAgendaNaTransacao.Autora, DateTimeOffset.UtcNow.AddMinutes(-1)));
        await agenda.Cenario.Contexto.SaveChangesAsync();
    }

    private static async Task ConferirRegistroNovoRecusadoAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, Guid participacao)
    {
        await AgendaDasBancasNoBancoDeTeste.MoverParaAntesDoDiaPermitidoAsync(agenda.Cenario.Contexto, sessao);

        using HttpResponseMessage resposta = await RegistrarAsync(agenda, sessao, "\"1\"", Registro(participacao, Presente));

        await ConferirRecusaDoRegistroAsync(resposta, HttpStatusCode.UnprocessableEntity, "registros[0]", "antes_do_dia_permitido");
        await ConferirAcoesDoRegistroAsync(agenda, presenca: false, falta: false);
        (await RegistrosAsync(agenda, participacao)).Should().Be(0);
    }

    // A correção é a falta, porque repetir a presença já registrada é recusado.
    private static async Task ConferirCorrecaoAceitaAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, Guid participacao)
    {
        await using MotivosDaFaltaDeTeste motivos = new(agenda.Cenario, agenda.Banca);
        Guid motivo = await motivos.IncluirAsync();

        using HttpResponseMessage corrigida = await CorrigirAsync(agenda, sessao, "\"2\"", Registro(participacao, Falta, motivo));

        await ConferirGravadaAsync(corrigida, sessao, versao: 3);
    }

    private static async Task CorrigirFaltaParaPresencaAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, Guid participacao)
    {
        using HttpResponseMessage corrigida = await CorrigirAsync(agenda, sessao, "\"2\"", Registro(participacao, Presente));
        await ConferirGravadaAsync(corrigida, sessao, versao: 3);
    }

    private static async Task ConferirRecusaDoRegistroAsync(HttpResponseMessage resposta, HttpStatusCode status, string campo, string codigo)
    {
        string completo = $"uniplus.selecao.sessao_da_banca.{codigo}";
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, status, completo);
        (await CamposECodigosAsync(resposta)).Should().Equal((campo, completo));
    }

    private static async Task ConferirAcoesDoRegistroAsync(AgendaPelaRotaDeTeste agenda, bool presenca, bool falta)
    {
        JsonElement lida = await SessaoAsync(agenda);
        (lida.GetProperty("registrarPresenca").GetProperty("permitida").GetBoolean(),
            lida.GetProperty("registrarFalta").GetProperty("permitida").GetBoolean()).Should().Be((presenca, falta));
    }

    private static string Caminho(Guid sessao) => $"{Sessoes}/{sessao}/presencas";

    private static object Registro(Guid? participacaoId, string situacao, Guid? motivoId = null) => new { participacaoId, situacao, motivoId };

    private static Task<HttpResponseMessage> RegistrarAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, string? ifMatch, params object[] registros) =>
        agenda.GravarAsync(Caminho(sessao), new { registros }, ifMatch);

    private static Task<HttpResponseMessage> CorrigirAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, string ifMatch, params object[] registros) =>
        agenda.GravarAsync(Caminho(sessao), new { registros, justificativaDaCorrecao = "Registro feito na pessoa errada." }, ifMatch);

    private static Task<HttpResponseMessage> RemarcarAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, string ifMatch, string? motivo = null) =>
        agenda.GravarAsync($"{Sessoes}/{sessao}/alteracoes",
            new { inicio = Inicio, termino = Inicio.AddHours(1), local = "Sala 4 do prédio de teste", motivoDaRemarcacao = motivo }, ifMatch);

    private static async Task<JsonElement> SessaoAsync(AgendaPelaRotaDeTeste agenda) =>
        (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).EnumerateArray().Single();

    private static Task<int> RegistrosAsync(AgendaPelaRotaDeTeste agenda, Guid participacao) =>
        agenda.Cenario.Contexto.PresencasNaSessao.AsNoTracking().CountAsync(registro => registro.ParticipacaoId == participacao);

    private static async Task ConferirGravadaAsync(HttpResponseMessage resposta, Guid sessao, int versao)
    {
        JsonElement gravada = await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.Created, "sessao-da-banca-gravada");
        resposta.Headers.ETag!.Tag.Should().Be($"\"{versao}\"");
        (gravada.GetProperty("id").GetGuid(), gravada.GetProperty("versaoDaSessao").GetInt32()).Should().Be((sessao, versao));
    }

    private static async Task ConferirPresencaAsync(AgendaPelaRotaDeTeste agenda, Guid inscricao)
    {
        JsonElement presente = (await SessaoAsync(agenda)).GetProperty("participantes")[0].GetProperty("presenca");
        presente.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be(Presente);
        presente.TryGetProperty("motivo", out _).Should().BeFalse();
        ConferirAcessosDaInscricao(agenda, inscricao, 1);
    }

    private static async Task ConferirFaltaCorrigidaAsync(AgendaPelaRotaDeTeste agenda, Guid motivo, Guid inscricao)
    {
        JsonElement lida = await SessaoAsync(agenda);
        lida.GetProperty("registrarPresenca").GetProperty("permitida").GetBoolean().Should().BeTrue();
        JsonElement presenca = lida.GetProperty("participantes")[0].GetProperty("presenca");
        LeituraPelaRotaDeTeste.Campos(presenca).Should().Equal("situacao", "motivo", "registradaEm", "corrigida");
        presenca.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be(Falta);
        (presenca.GetProperty("motivo").GetProperty("id").GetGuid(), presenca.GetProperty("motivo").GetProperty("descricao").GetString())
            .Should().Be((motivo, MotivosDaFaltaDeTeste.Descricao));
        presenca.GetProperty("corrigida").GetBoolean().Should().BeTrue();
        ConferirAcessosDaInscricao(agenda, inscricao, 2);
    }

    private static void ConferirAcessosDaInscricao(AgendaPelaRotaDeTeste agenda, Guid inscricao, int quantidade)
    {
        RegistroDecisaoAcesso[] registros = agenda.Registros.Where(static registro => registro.ResourceTipo == ResourceTiposSelecao.Inscricao).ToArray();
        registros.Should().HaveCount(quantidade);
        foreach (RegistroDecisaoAcesso registro in registros)
        {
            registro.ResourceId.Should().Be(inscricao);
            registro.Permissao.Should().Be(PermissaoSelecao.SessoesDaBancaRegistrarPresenca.Codigo);
        }
    }

    // O registro corrigido continua no banco, e a justificativa não se lê nele.
    private static async Task ConferirHistoricoAsync(AgendaPelaRotaDeTeste agenda, Guid participacao, Guid motivo)
    {
        List<PresencaNaSessao> registros = await agenda.Cenario.Contexto.PresencasNaSessao.AsNoTracking()
            .Where(registro => registro.ParticipacaoId == participacao).OrderBy(registro => registro.Numero).ToListAsync();
        registros.Select(static registro => registro.Numero).Should().Equal(1, 2);
        foreach (PresencaNaSessao registro in registros)
        {
            registro.SituacaoCifrada.Should().NotBeEmpty();
            registro.SituacaoHmac.Should().NotBeEmpty();
            string bytes = Encoding.UTF8.GetString(registro.SituacaoCifrada);
            bytes.Should().NotContain(Presente).And.NotContain(Falta).And.NotContain(motivo.ToString());
        }
        await ConferirSituacoesDoHistoricoAsync(agenda, registros, motivo);
        registros[0].Justificativa.Should().BeNull();
        Encoding.UTF8.GetString(registros[1].Justificativa!.ParaBytes()).Should().NotContain("Registro feito");
    }

    private static async Task ConferirSituacoesDoHistoricoAsync(
        AgendaPelaRotaDeTeste agenda, List<PresencaNaSessao> registros, Guid motivo)
    {
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        SituacaoGuardadaDaPresenca guarda = new(escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(),
            escopo.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>());
        foreach (PresencaNaSessao registro in registros)
            await guarda.RestaurarAsync(registro, CancellationToken.None);
        (registros[0].Situacao, registros[0].MotivoId).Should().Be((SituacaoDaPresenca.Presente, (Guid?)null));
        (registros[1].Situacao, registros[1].MotivoId).Should().Be((SituacaoDaPresenca.Falta, (Guid?)motivo));
    }

    private static async Task ConferirQueNaoGravaNemVeAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, Guid participacao)
    {
        using HttpResponseMessage gravacao = await RegistrarAsync(agenda, sessao, "\"2\"", Registro(participacao, Presente));

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(gravacao, HttpStatusCode.NotFound, "uniplus.selecao.processo_seletivo.nao_encontrado");
        (await SessaoAsync(agenda)).GetRawText().Should().NotContainEquivalentOf("presenca").And.NotContain(Presente);
    }

    private static async Task ConferirRemarcacaoAceitaAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, string daUnidade)
    {
        agenda.VoltarA(daUnidade);
        using HttpResponseMessage remarcada = await RemarcarAsync(agenda, sessao, "\"3\"", "Motivo fictício.");
        await ConferirGravadaAsync(remarcada, sessao, versao: 4);
    }

    private static async Task ConferirRemarcacaoImpedidaAsync(AgendaPelaRotaDeTeste agenda, Guid sessao)
    {
        using HttpResponseMessage resposta = await RemarcarAsync(agenda, sessao, "\"2\"");

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.sessao_da_banca.remarcacao_impedida");
        (await resposta.Content.ReadAsStringAsync()).Should().NotContainEquivalentOf("falta");
        JsonElement lida = await SessaoAsync(agenda);
        lida.GetProperty("participantes")[0].GetProperty("remarcar").GetProperty("permitida").GetBoolean().Should().BeFalse();
        lida.GetRawText().Should().NotContainEquivalentOf("falta");
    }

    private static async Task<(string? Campo, string? Codigo)[]> CamposECodigosAsync(HttpResponseMessage resposta)
    {
        JsonElement problema = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        return [.. problema.GetProperty("errors").EnumerateArray().Select(static erro => (
            erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null, erro.GetProperty("code").GetString()))];
    }
}
