namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

[Collection(SalasDaSessaoNoPostgres.Nome)]
public sealed class ConvitesNaSubstituicaoTests(SalasDaSessaoFixture fixture)
{
    private const string EmailTitular = "titular@instituicao.test";
    private const string EmailSubstituta = "substituta@instituicao.test";

    [Fact]
    public async Task Registrar_SubstituicaoDuranteSessao_TrocaConvidadaNasDuasSalas()
    {
        fixture.Google.Limpar();
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarNoHostAsync(fixture, fixture.Factory, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar, PermissaoSelecao.BancasDesignar);
        DesignacaoNaBanca titular = await DesignarAsync(agenda, "titular", EmailTitular, TitularidadeNaBanca.Titular);
        DesignacaoNaBanca substituta = await DesignarAsync(agenda, "substituta", EmailSubstituta, TitularidadeNaBanca.Suplente);
        Guid sessaoId = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        SessaoAgendada sessao = await AguardarConvitesAsync(agenda, sessaoId, EmailTitular, EmailSubstituta);
        await RegistrarAsync(agenda, titular.Id, substituta.Id);
        await AguardarConvitesAsync(agenda, sessaoId, EmailSubstituta, EmailTitular);
        fixture.Google.Convidados[sessao.Salas!.Entrevista.EventoId!].Should().Contain(EmailSubstituta).And.NotContain(EmailTitular);
        fixture.Google.Convidados[sessao.Salas.Discussao.EventoId!].Should().Contain(EmailSubstituta).And.NotContain(EmailTitular);
    }

    private static async Task RegistrarAsync(AgendaPelaRotaDeTeste agenda, Guid titular, Guid substituta)
    {
        using HttpResponseMessage resposta = await agenda.GravarAsync("substituicoes", new
        {
            designacaoSubstituidaId = titular,
            designacaoSubstitutaId = substituta,
            inicio = AgendaPelaRotaDeTeste.Inicio.AddMinutes(-10),
            fim = AgendaPelaRotaDeTeste.Inicio.AddHours(2),
            motivo = "motivo de teste",
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<DesignacaoNaBanca> DesignarAsync(AgendaPelaRotaDeTeste agenda, string conta, string email, TitularidadeNaBanca titularidade)
    {
        PessoaDaBanca pessoa = new("emissor", conta);
        DesignacaoNaBanca designacao = await agenda.Cenario.DesignarAsync(agenda.Banca, pessoa, FuncaoNaBanca.Integrante, titularidade);
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        ContatoDaPessoaNoProcessoRepository contatos = new(agenda.Cenario.Contexto, escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>());
        ContatoDaPessoaNoProcesso contato = ContatoDaPessoaNoProcesso.Criar(agenda.Cenario.ProcessoId, pessoa,
            ContatoInformado.Criar("(94) 99999-0000", "contato@exemplo.test").Value!);
        contato.GravarEmailInstitucional(Email.Criar(email).Value!);
        await contatos.GravarAsync(contato, default);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        return designacao;
    }

    private async Task<SessaoAgendada> AguardarConvitesAsync(AgendaPelaRotaDeTeste agenda, Guid id, string presente, string ausente)
    {
        SessaoAgendada? lida = null;
        await EsperaPorCondicao.AguardarAsync(async ct =>
        {
            lida = await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(s => s.Id == id, ct);
            string? entrevista = lida.Salas?.Entrevista.EventoId;
            string? discussao = lida.Salas?.Discussao.EventoId;
            return entrevista is not null && discussao is not null && TemConvidada(entrevista, presente, ausente)
                && TemConvidada(discussao, presente, ausente);
        }, TimeSpan.FromSeconds(30), () => Task.FromResult("Os convites não foram atualizados."));
        return lida!;
    }

    private bool TemConvidada(string evento, string presente, string ausente) =>
        fixture.Google.Convidados.TryGetValue(evento, out IReadOnlyCollection<string>? emails) && emails.Contains(presente) && !emails.Contains(ausente);
}
