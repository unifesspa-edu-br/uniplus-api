namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;

/// <summary>Os três comandos gravam no banco e se leem de volta, e a participação que vale é a última de cada pessoa.</summary>
public sealed class GravacaoDaAgendaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly byte[] DaEntrevista = [1, 2, 3];
    private static readonly byte[] DaDiscussao = [4, 5, 6];

    [Fact]
    public async Task Agendar_Videoconferencia_GravaASessaoSemLinksEAParticipacao()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture, porVideoconferencia: true);
        ParticipantePedido pessoa = await cenario.NovaPessoaAsync();

        (Guid sessaoId, _) = await cenario.AgendarAsync(Videoconferencia, pessoa);

        SessaoAgendada sessao = await cenario.SessaoAsync(sessaoId);
        (sessao.BancaId, sessao.ChamadaId, sessao.VersaoDaSessao, sessao.Local, sessao.AgendadaPorContaId)
            .Should().Be((cenario.Banca.BancaId, cenario.Banca.ChamadaId, 1, null, ComandosDaAgendaNaTransacao.Autora.ContaId));
        (sessao.LinkDaEntrevista, sessao.LinkDaDiscussao).Should().Be((null, null));
        (await cenario.ParticipacoesAsync(pessoa)).Should().ContainSingle().Which.SessaoId.Should().Be(sessaoId);
    }

    [Fact(DisplayName = "A alteração guarda como a sessão estava, inclusive os links, que ela não muda")]
    public async Task Alterar_Horario_GuardaComoASessaoEstavaEConservaOsLinks()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture, porVideoconferencia: true);
        (Guid sessaoId, _) = await cenario.AgendarAsync(Videoconferencia, await cenario.NovaPessoaAsync());
        await GravarLinksAsync(cenario.Contexto, sessaoId, DaEntrevista, DaDiscussao);
        SessaoAgendada antes = await cenario.SessaoAsync(sessaoId);

        Result<SessaoDaBancaGravadaDto> resultado = await ConfirmarAsync(cenario,
            comandos => comandos.AlterarAsync(sessaoId, 1, Videoconferencia with { Termino = Inicio.AddHours(2) }));

        resultado.Value.Should().Be(new SessaoDaBancaGravadaDto(sessaoId, 2));
        AlteracaoDaSessao alteracao = await cenario.Contexto.AlteracoesDaSessao.AsNoTracking().SingleAsync(gravada => gravada.SessaoId == sessaoId);
        (alteracao.Numero, alteracao.InicioAnterior, alteracao.TerminoAnterior).Should().Be((1, antes.IniciaEm, antes.TerminaEm));
        SessaoAgendada depois = await cenario.SessaoAsync(sessaoId);
        ConferirLinks(alteracao.LinkDaEntrevistaAnterior, alteracao.LinkDaDiscussaoAnterior);
        ConferirLinks(depois.LinkDaEntrevista, depois.LinkDaDiscussao);
    }

    [Fact(DisplayName = "Quem passa de sessão deixa de participar da anterior, e volta a ela por uma participação nova")]
    public async Task Incluir_PessoaQueVaiEVolta_ValeSoAUltimaParticipacao()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid primeira, ParticipantePedido[] daPrimeira) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync(), await cenario.NovaPessoaAsync());
        (Guid segunda, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());

        (await ConfirmarAsync(cenario, comandos => comandos.IncluirAsync(segunda, 1, daPrimeira[0]))).Value.Should().Be(new SessaoDaBancaGravadaDto(segunda, 2));
        ParticipantePedido naSegunda = (await cenario.ComAParticipacaoVigenteAsync(daPrimeira[0])).Single();
        (await ConfirmarAsync(cenario, comandos => comandos.IncluirAsync(primeira, 2, naSegunda))).Value.Should().Be(new SessaoDaBancaGravadaDto(primeira, 3));

        (await cenario.SessaoAsync(segunda)).VersaoDaSessao.Should().Be(3);
        (await cenario.LerAsync(daPrimeira)).Select(lida => lida.ParticipacaoVigente!.Sessao.Id).Should().Equal(primeira, primeira);
        (await cenario.ParticipacoesAsync(naSegunda)).Should().HaveCount(3);
    }

    [Fact]
    public async Task ListarAvaliacoesNaAgenda_SemSessaoEDeOutraChamada_TrazSoAsDaChamada()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        ParticipantePedido semSessao = await cenario.NovaPessoaAsync();
        ParticipantePedido deOutraChamada = await cenario.NovaPessoaAsync(Guid.CreateVersion7());

        IReadOnlyList<AvaliacaoNaAgenda> lidas = await cenario.LerAsync(semSessao, deOutraChamada);

        lidas.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { semSessao.ConvocacaoId, cenario.Banca.BancaId, cenario.Banca.ChamadaId, ParticipacaoVigente = (ParticipacaoNaAgenda?)null });
    }

    [Fact(DisplayName = "Quem já saiu da sessão continua entre os que participaram dela")]
    public async Task ListarConvocacoesQueJaParticiparam_PessoaQueSaiu_ContinuaNaLista()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid origem, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync(), await cenario.NovaPessoaAsync());
        await cenario.AgendarAsync(Presencial, pessoas[0]);

        IReadOnlyList<Guid> participaram = await ComandosDaAgendaNaTransacao.Repositorio(cenario.Contexto)
            .ListarConvocacoesQueJaParticiparamAsync(origem, CancellationToken.None);

        participaram.Should().BeEquivalentTo(pessoas.Select(pessoa => pessoa.ConvocacaoId));
    }

    [Fact(DisplayName = "Os links só saem pela banca da sessão, e vêm vazios enquanto ninguém os informou")]
    public async Task ObterLinks_SoPelaBancaDaSessao()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture, porVideoconferencia: true);
        (Guid sessaoId, _) = await cenario.AgendarAsync(Videoconferencia, await cenario.NovaPessoaAsync());
        AgendaDasBancasRepository agenda = ComandosDaAgendaNaTransacao.Repositorio(cenario.Contexto);
        (await agenda.ObterLinksAsync(sessaoId, cenario.Banca.BancaId, CancellationToken.None)).Should().Be(new LinksCifradosDaSessao(null, null));
        await GravarLinksAsync(cenario.Contexto, sessaoId, DaEntrevista, DaDiscussao);

        LinksCifradosDaSessao links = (await agenda.ObterLinksAsync(sessaoId, cenario.Banca.BancaId, CancellationToken.None))!;

        ConferirLinks(links.Entrevista, links.Discussao);
        (await agenda.ObterLinksAsync(sessaoId, Guid.CreateVersion7(), CancellationToken.None)).Should().BeNull();
    }

    private static void ConferirLinks(LinkDaSalaCifrado? daEntrevista, LinkDaSalaCifrado? daDiscussao)
    {
        daEntrevista!.ParaBytes().Should().Equal(DaEntrevista);
        daDiscussao!.ParaBytes().Should().Equal(DaDiscussao);
    }

    private async Task<Result<SessaoDaBancaGravadaDto>> ConfirmarAsync(
        AgendaDasBancasNoBancoDeTeste cenario, Func<ComandosDaAgendaNaTransacao, Task<Result<SessaoDaBancaGravadaDto>>> comando)
    {
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Result<SessaoDaBancaGravadaDto> resultado = await comando(new(transacao, cenario));
        await transacao.ConfirmarAsync();
        return resultado;
    }
}
