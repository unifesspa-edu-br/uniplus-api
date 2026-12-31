namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OfertasNaAgendaTests
{
    [Fact]
    public async Task Handle_DuasChamadas_DevolveAsOfertasDasVersoesDasConvocacoes()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        ConvocacaoSemSessao primeira = NovaConvocacao();
        ConvocacaoSemSessao segunda = NovaConvocacao();
        ConvocacaoView primeiraView = Preparar(cenario, primeira, "Curso um", "Cidade um");
        ConvocacaoView segundaView = Preparar(cenario, segunda, "Curso dois", "Cidade dois");
        cenario.Convocacoes.PorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([primeiraView, segundaView]);
        cenario.MostrarSemSessao(primeira, segunda);

        IReadOnlyList<ConvocacaoSemSessaoDto> itens = (await cenario.ListarSemSessaoAsync()).Itens;

        (itens[0].Curso, itens[0].CidadeDoLocalDeOferta).Should().Be(("Curso um", "Cidade um"));
        (itens[1].Curso, itens[1].CidadeDoLocalDeOferta).Should().Be(("Curso dois", "Cidade dois"));
        await cenario.Convocacoes.Received(1).PorIdsAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2), Arg.Any<CancellationToken>());
    }

    private static ConvocacaoSemSessao NovaConvocacao() => new()
    {
        Id = Guid.CreateVersion7(),
        ChamadaId = Guid.CreateVersion7(),
        InscricaoId = Guid.CreateVersion7(),
        NumeroInscricao = "123",
    };

    [Fact]
    public async Task Handle_QuemAgenda_RegistraAntesDeLerAsConvocacoes()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        ConvocacaoSemSessao convocacao = NovaConvocacao();
        cenario.MostrarSemSessao(convocacao);

        await cenario.ListarSemSessaoAsync();

        Received.InOrder(() =>
        {
            _ = cenario.Verificador.RegistrarParaCadaAsync(cenario.Acesso.Decisao, ResourceTiposSelecao.Inscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == convocacao.InscricaoId), true, Arg.Any<CancellationToken>());
            _ = cenario.Convocacoes.PorIdsAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == convocacao.Id), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Listar_SessaoDeQuemAgenda_DevolveOfertaDaPessoa()
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaAgendar);
        SessaoNaAgenda sessao = cenario.Sessao(CenarioDaAgendaDeTeste.Presencial, ("123", true));
        ParticipacaoNaSessao participante = sessao.Vigentes.Single();
        ConvocacaoSemSessao convocacao = ConvocacaoDaSessao(sessao, participante);
        ConvocacaoView view = Preparar(cenario, convocacao, "Curso de teste", "Cidade de teste");
        cenario.Convocacoes.PorIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([view]);
        cenario.Mostrar(sessao);

        ParticipanteDaSessaoDto pessoa = (await cenario.ListarAsync()).Itens.Single().Participantes.Single();

        (pessoa.Curso, pessoa.CidadeDoLocalDeOferta).Should().Be(("Curso de teste", "Cidade de teste"));
    }

    internal static ConvocacaoSemSessao ConvocacaoDaSessao(SessaoNaAgenda sessao, ParticipacaoNaSessao participante) => new()
    {
        Id = participante.ConvocacaoId,
        ChamadaId = sessao.Sessao.ChamadaId,
        InscricaoId = participante.InscricaoId,
        NumeroInscricao = "123"
    };

    internal static ConvocacaoView Preparar(CenarioDasConsultasDaAgenda cenario, ConvocacaoSemSessao convocacao, string curso, string cidade, string modalidade = "AC")
    {
        Guid processo = cenario.Agenda.Banca.ProcessoSeletivoId;
        Guid oferta = Guid.CreateVersion7();
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processo);
        ConfiguracaoPublicada original = cenario.Agenda.Codecs.Reidratar(cenario.Agenda.VersaoDaChamada).Value!.Configuracao;
        ConfiguracaoPublicada configuracao = OfertasDeTeste.ComDistribuicao(original, OfertasDaIndicacaoDeTeste.Oferta(oferta, curso, cidade, "LI_PCD"));
        DivulgacaoDeTeste.ConfigurarDivulgada(cenario.Agenda.Processos, cenario.Agenda.Codecs, versao, configuracao);
        cenario.Agenda.Processos.ObterVersaoDoProcessoAsync(processo, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        return new(convocacao.Id, convocacao.ChamadaId, convocacao.InscricaoId, 1, processo, "fase", versao.Id,
            new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1)), new(oferta, modalidade, "Nome anterior"));
    }
}
