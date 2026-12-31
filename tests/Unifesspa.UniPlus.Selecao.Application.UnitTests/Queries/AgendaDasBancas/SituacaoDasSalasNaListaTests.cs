namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

public sealed class SituacaoDasSalasNaListaTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar, "POR_CRIAR", "Sala por criar")]
    [InlineData(SituacaoDaSala.AguardandoConferencia, "AGUARDANDO_CONFERENCIA", "Aguardando o link da sala")]
    [InlineData(SituacaoDaSala.Configurando, "CONFIGURANDO", "Sala em configuração")]
    [InlineData(SituacaoDaSala.Pronta, "PRONTA", "Sala pronta")]
    [InlineData(SituacaoDaSala.NaoCriada, "NAO_CRIADA", "Sala não criada")]
    [InlineData(SituacaoDaSala.PorCancelar, "POR_CANCELAR", "Sala por cancelar")]
    [InlineData(SituacaoDaSala.Cancelada, "CANCELADA", "Sala cancelada")]
    [InlineData(SituacaoDaSala.LinkInformado, "LINK_INFORMADO", "Link informado à mão")]
    public async Task Listar_SalaEmCadaSituacao_DevolveCodigoERotulo(SituacaoDaSala situacao, string codigo, string rotulo)
    {
        CenarioDasConsultasDaAgenda cenario = Criar();
        SessaoNaAgenda item = cenario.Sessao(Videoconferencia);
        item.Sessao.AtualizarSalas(true);
        Preparar(item.Sessao.Salas!.Entrevista, situacao);
        Preparar(item.Sessao.Salas.Discussao, situacao);
        cenario.Mostrar(item);
        SessaoAgendadaDto dto = (await cenario.ListarAsync()).Itens.Single();
        (dto.SalaDaEntrevista!.Codigo, dto.SalaDaEntrevista.Rotulo).Should().Be((codigo, rotulo));
        (dto.SalaDaDiscussao!.Codigo, dto.SalaDaDiscussao.Rotulo).Should().Be((codigo, rotulo));
        CodigoComRotulo<SituacaoDosConvites>? esperado = situacao == SituacaoDaSala.Pronta
            ? CodigoComRotulo<SituacaoDosConvites>.De(SituacaoDosConvites.PorEnviar) : null;
        dto.ConvitesDaEntrevista.Should().Be(esperado);
        dto.ConvitesDaDiscussao.Should().Be(esperado);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public async Task Listar_SemSalasOuIntegracaoOuPresencial_OmiteSituacoes(bool ligada, bool registrar, bool presencial)
    {
        CenarioDasConsultasDaAgenda cenario = Criar(presencial ? "PRESENCIAL" : "VIDEOCONFERENCIA");
        cenario.Integracao.Ligada.Returns(ligada);
        SessaoNaAgenda item = cenario.Sessao(presencial ? Presencial : Videoconferencia);
        if (registrar) item.Sessao.AtualizarSalas(true);
        cenario.Mostrar(item);
        string json = JsonSerializer.Serialize((await cenario.ListarAsync()).Itens.Single(), Json);
        json.Should().NotContain("salaDaEntrevista").And.NotContain("salaDaDiscussao")
            .And.NotContain("convitesDaEntrevista").And.NotContain("convitesDaDiscussao");
    }

    [Fact]
    public async Task Listar_IntegracaoLigada_AcoesRefletemSituacaoDeCadaSala()
    {
        CenarioDasConsultasDaAgenda cenario = Criar();
        SessaoNaAgenda item = cenario.Sessao(Videoconferencia);
        item.Sessao.AtualizarSalas(true);
        item.Sessao.Salas!.Discussao.FalhaDefinitiva(DateTimeOffset.UnixEpoch);
        cenario.Mostrar(item);
        AcoesDaSessaoDto acoes = (await cenario.ListarAsync()).Itens.Single().Acoes!;
        acoes.InformarLinkDaEntrevista.Should().Be(new AcaoDaSessaoDto(false, SessaoDaBancaErrors.SalaAindaEmCriacao().Message));
        acoes.InformarLinkDaDiscussao.Should().Be(new AcaoDaSessaoDto(true, null));
    }

    private static CenarioDasConsultasDaAgenda Criar(string forma = "VIDEOCONFERENCIA")
    {
        CenarioDasConsultasDaAgenda cenario = new(PermissaoSelecao.SessoesDaBancaConduzir, forma);
        cenario.Integracao.Ligada.Returns(true);
        return cenario;
    }

    private static void Preparar(SalaDaSessao sala, SituacaoDaSala situacao)
    {
        if (situacao == SituacaoDaSala.PorCriar) return;
        if (situacao == SituacaoDaSala.LinkInformado) { sala.InformarLink(); return; }
        if (situacao == SituacaoDaSala.NaoCriada) { sala.FalhaDefinitiva(DateTimeOffset.UnixEpoch); return; }
        sala.ReservarEvento("evento");
        if (situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada) { Cancelar(sala, situacao); return; }
        sala.EventoCriado();
        if (situacao == SituacaoDaSala.AguardandoConferencia) return;
        sala.ConferenciaDisponivel("sala");
        if (situacao == SituacaoDaSala.Pronta) sala.RegistrarConfiguracao(true, true);
    }

    private static void Cancelar(SalaDaSessao sala, SituacaoDaSala situacao)
    {
        sala.Cancelar();
        if (situacao == SituacaoDaSala.Cancelada) sala.CancelamentoConfirmado();
    }
}
