namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static AgendaPelaRotaDeTeste;

/// <summary>Quem recebe o nome das pessoas na agenda.</summary>
[Collection(CascadingCollection.Name)]
public sealed class NomeNaAgendaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    private const string NomeCivil = "Amanda Exemplo da Silva";
    private const string NomeSocial = "Ariel Exemplo da Silva";

    [Theory(DisplayName = "A banca recebe o nome de exibição: o social de quem o prefere, e o civil dos demais")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sessoes_ComoBanca_TrazemONomeDeExibicao(bool prefereONomeSocial)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Presidencia);
        await AgendarPessoaComNomeAsync(agenda, prefereONomeSocial);
        string esperado = prefereONomeSocial ? NomeSocial : NomeCivil;

        (await ParticipanteAsync(agenda)).GetProperty("nome").GetString().Should().Be(esperado);
        agenda.EntrarOutraPessoa();
        await agenda.HabilitarParaConsultarAsync();
        (await ParticipanteAsync(agenda)).GetProperty("nome").GetString().Should().Be(esperado);
    }

    [Fact(DisplayName = "Quem só agenda pela unidade recebe o nome nas duas listas")]
    public async Task Listas_DeQuemAgenda_TrazemQuemEstaNaBanca()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        await PrepararPessoasComOfertaAsync(agenda);

        JsonElement sessoes = await agenda.CorpoAsync(Sessoes, "sessao-da-banca");
        JsonElement semSessaoLista = await agenda.CorpoAsync(SemSessao, "convocacao-sem-sessao-da-banca");

        sessoes.GetRawText().Should().Contain(NomeSocial);
        semSessaoLista.GetRawText().Should().Contain(NomeSocial);
        ConferirOferta(sessoes[0].GetProperty("participantes")[0]);
        ConferirOferta(semSessaoLista[0]);
    }

    private static async Task PrepararPessoasComOfertaAsync(AgendaPelaRotaDeTeste agenda)
    {
        (ConvocacaoDaChamada agendada, Guid chamadaId) = await agenda.NovaConvocacaoComChamadaAsync(2);
        await IncluirNomeDaPessoaAsync(agenda, agendada, prefereONomeSocial: true);
        await agenda.AgendarAsync(agendada.Id, chamadaId: chamadaId);
        (ConvocacaoDaChamada semSessao, _) = await agenda.NovaConvocacaoComChamadaAsync(3);
        await IncluirNomeDaPessoaAsync(agenda, semSessao, prefereONomeSocial: true);
    }

    private static void ConferirOferta(JsonElement pessoa)
    {
        pessoa.GetProperty("curso").GetString().Should().NotBeNullOrWhiteSpace();
        pessoa.GetProperty("cidadeDoLocalDeOferta").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact(DisplayName = "Quem agenda pela unidade e está designado recebe o nome e as ações, com o acesso registrado pela designação, que libera o tipo de deficiência")]
    public async Task Sessoes_DaUnidadeEDaBanca_TrazemONomeEAsAcoes()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.SessoesDaBancaConsultar);
        await agenda.DesignarAsync();
        ConvocacaoDaChamada convocacao = await AgendarPessoaComNomeAsync(agenda, prefereONomeSocial: true);

        JsonElement sessao = (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).EnumerateArray().Single();

        sessao.GetProperty("participantes")[0].GetProperty("nome").GetString().Should().Be(NomeSocial);
        sessao.TryGetProperty("acoes", out _).Should().BeTrue();
        RegistroDecisaoAcesso registro = agenda.Registros.Single(static registro => registro.ResourceTipo == ResourceTiposSelecao.Inscricao);
        (registro.InscricaoId, registro.Permissao).Should().Be((convocacao.InscricaoId, PermissaoSelecao.SessoesDaBancaConsultar.Codigo));
    }

    private static async Task<JsonElement> ParticipanteAsync(AgendaPelaRotaDeTeste agenda) =>
        (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).EnumerateArray().Single().GetProperty("participantes").EnumerateArray().Single();

    private static async Task<ConvocacaoDaChamada> AgendarPessoaComNomeAsync(AgendaPelaRotaDeTeste agenda, bool prefereONomeSocial)
    {
        ConvocacaoDaChamada convocacao = await NovaPessoaComNomeAsync(agenda, prefereONomeSocial);
        await agenda.AgendarAsync(convocacao.Id);
        return convocacao;
    }

    private static async Task<ConvocacaoDaChamada> NovaPessoaComNomeAsync(AgendaPelaRotaDeTeste agenda, bool prefereONomeSocial)
    {
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        await IncluirNomeDaPessoaAsync(agenda, convocacao, prefereONomeSocial);
        return convocacao;
    }

    private static async Task IncluirNomeDaPessoaAsync(AgendaPelaRotaDeTeste agenda, ConvocacaoDaChamada convocacao, bool prefereONomeSocial)
    {
        Guid preenchimento = IncluirPreenchimento(agenda, convocacao.InscricaoId);
        await IncluirNomeAsync(agenda, Resposta(convocacao, preenchimento, "NOME", TipoDoValorDeResposta.Texto), NomeCivil);
        await IncluirNomeAsync(agenda, Resposta(convocacao, preenchimento, "NOME_SOCIAL", TipoDoValorDeResposta.Texto), NomeSocial);
        RespostaDaInscricaoRecord preferencia = Resposta(convocacao, preenchimento, "DESEJA_NOME_SOCIAL", TipoDoValorDeResposta.SimOuNao);
        preferencia.ValorSimOuNao = prefereONomeSocial;
        agenda.Cenario.Contexto.RespostasDaInscricao.Add(preferencia);
        await agenda.Cenario.Contexto.SaveChangesAsync();
    }

    private static Guid IncluirPreenchimento(AgendaPelaRotaDeTeste agenda, Guid inscricaoId)
    {
        PreenchimentoDoFormularioRecord preenchimento = new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            FormularioCodigo = "INSCRICAO",
            FaseChave = "INSCRICAO",
            VersaoConfiguracaoId = agenda.Cenario.VersaoId,
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Rascunho,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        agenda.Cenario.Contexto.PreenchimentosDoFormulario.Add(preenchimento);
        return preenchimento.Id;
    }

    // O nome é identificador e fica cifrado, com a chave da API.
    private static async Task IncluirNomeAsync(AgendaPelaRotaDeTeste agenda, RespostaDaInscricaoRecord resposta, string nome)
    {
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        resposta.ValorCifrado = await escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>().EncryptAsync(
            SelecaoEncryptionKeys.IdentificadoresAesGcm, JsonSerializer.SerializeToUtf8Bytes(nome), CancellationToken.None);
        agenda.Cenario.Contexto.RespostasDaInscricao.Add(resposta);
    }

    private static RespostaDaInscricaoRecord Resposta(ConvocacaoDaChamada convocacao, Guid preenchimento, string dado, TipoDoValorDeResposta tipo) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = convocacao.InscricaoId,
        PreenchimentoId = preenchimento,
        DadoCodigo = dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = tipo,
    };
}
