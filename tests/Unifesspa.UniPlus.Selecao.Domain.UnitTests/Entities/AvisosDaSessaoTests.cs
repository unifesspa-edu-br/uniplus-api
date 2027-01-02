namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class AvisosDaSessaoTests
{
    private const string Entrevista = "https://salas.example.org/entrevista";
    private const string OutraEntrevista = "https://salas.example.org/outra";
    private const string Discussao = "https://salas.example.org/discussao";

    [Fact(DisplayName = "O agendamento pede um aviso para cada pessoa, com o primeiro número")]
    public void Agendar_DuasPessoas_PublicaUmAvisoPorParticipacao()
    {
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) =
            new SessaoAgendadaBuilder().Presencial().Com(Avaliacao(), Avaliacao()).Agendar();

        Avisos(sessao).Should().Equal((participantes[0].Id, 1, false), (participantes[1].Id, 1, false));
    }

    [Fact(DisplayName = "A inclusão pede aviso só para quem entrou, com o número atual da sessão")]
    public void Incluir_PessoaNova_PublicaSoOAvisoDela()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        Alterar(sessao, []);
        sessao.DequeueDomainEvents();
        AvaliacaoNaAgenda nova = Avaliacao();
        InclusaoConferida conferida = sessao.ConferirInclusao(new([Pedido(nova)], MotivoInformado: false), [nova], RegrasCompletas, [], [], Agora).Value!;

        ParticipanteDaSessao incluida = sessao.Incluir(conferida, null, Autor).Single();

        Avisos(sessao).Should().Equal((incluida.Id, 2, false));
    }

    [Fact(DisplayName = "A alteração pede aviso para cada participação que ainda vale, com o número novo")]
    public void Alterar_ComParticipacoesVigentes_PublicaUmAvisoPorParticipacao()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        sessao.DequeueDomainEvents();
        Guid[] vigentes = [Guid.NewGuid(), Guid.NewGuid()];

        Alterar(sessao, vigentes);

        Avisos(sessao).Should().Equal((vigentes[0], 2, true), (vigentes[1], 2, true));
    }

    [Fact]
    public void InformarLinks_TrocaDaEntrevista_PublicaUmAvisoPorParticipacaoVigente()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.DequeueDomainEvents();
        Guid[] vigentes = [Guid.NewGuid(), Guid.NewGuid()];
        Informar(sessao, Entrevista, null, null, vigentes);

        Informar(sessao, OutraEntrevista, null, Entrevista, vigentes);

        Avisos(sessao).Should().Equal((vigentes[0], 2, true), (vigentes[1], 2, true));
    }

    [Fact]
    public void InformarLinks_PrimeiraEntrevistaEDiscussao_NaoPublicaAviso()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.DequeueDomainEvents();
        Guid[] vigentes = [Guid.NewGuid()];

        Informar(sessao, Entrevista, null, null, vigentes);
        Informar(sessao, null, Discussao, Entrevista, vigentes);

        Avisos(sessao).Should().BeEmpty();
    }

    private static void Informar(SessaoAgendada sessao, string? entrevista, string? discussao, string? anterior, IReadOnlyCollection<Guid> vigentes)
    {
        LinksConferidos conferidos = sessao.ConferirLinks(new(entrevista, discussao), new(LinkDaSala.Ler(anterior), null), Agora, false).Value!;
        LinkDaSalaCifrado? cifrada = conferidos.Entrevista is { } link ? LinkDaSalaCifrado.Reidratar(link.ParaBytes()) : null;
        LinkDaSalaCifrado? cifradaDiscussao = conferidos.Discussao is { } sala ? LinkDaSalaCifrado.Reidratar(sala.ParaBytes()) : null;
        sessao.InformarLinks(conferidos, cifrada, cifradaDiscussao, Autor, vigentes);
    }

    private static IEnumerable<(Guid, int, bool)> Avisos(SessaoAgendada sessao) =>
    [
        .. sessao.DequeueDomainEvents().Cast<SessaoDoParticipanteDefinidaEvent>()
            .Select(static aviso => (aviso.ParticipacaoId, aviso.NumeroDoAviso, aviso.EhAlteracao)),
    ];

    private static void Alterar(SessaoAgendada sessao, IReadOnlyCollection<Guid> vigentes)
    {
        SessaoPedida pedida = new SessaoAgendadaBuilder().ComLocal("Sala 9").Pedida();
        sessao.Alterar(sessao.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.Livre, MotivoInformado: false), [], Agora).Value!, null, Autor, vigentes);
    }
}
