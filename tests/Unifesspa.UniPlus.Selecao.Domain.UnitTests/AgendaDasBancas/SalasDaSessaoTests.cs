namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SalasDaSessaoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(false, false, SituacaoDaSala.PorCriar, SituacaoDaSala.PorCriar)]
    [InlineData(true, false, SituacaoDaSala.LinkInformado, SituacaoDaSala.PorCriar)]
    [InlineData(false, true, SituacaoDaSala.PorCriar, SituacaoDaSala.LinkInformado)]
    [InlineData(true, true, SituacaoDaSala.LinkInformado, SituacaoDaSala.LinkInformado)]
    public void AtualizarSalas_ComLinksAnteriores_PreservaOsLinks(bool entrevista, bool discussao,
        SituacaoDaSala situacaoEntrevista, SituacaoDaSala situacaoDiscussao)
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        if (entrevista || discussao) InformarLinks(sessao, entrevista, discussao);
        sessao.AtualizarSalas(true);
        sessao.Salas!.Entrevista.Situacao.Should().Be(situacaoEntrevista);
        sessao.Salas.Discussao.Situacao.Should().Be(situacaoDiscussao);
        sessao.Salas.Entrevista.EventoId.Should().BeNull();
        sessao.Salas.Discussao.EventoId.Should().BeNull();
    }

    private static void InformarLinks(SessaoAgendada sessao, bool entrevista, bool discussao)
    {
        LinksPedidos pedidos = new(entrevista ? "https://salas.example.org/entrevista" : null,
            discussao ? "https://salas.example.org/discussao" : null);
        LinksConferidos conferidos = sessao.ConferirLinks(pedidos, new(null, null), Agora, false).Value!;
        sessao.InformarLinks(conferidos, Cifrar(conferidos.Entrevista), Cifrar(conferidos.Discussao), SessaoAgendadaBuilder.Autor, []);
    }

    private static LinkDaSalaCifrado? Cifrar(LinkDaSala? link) =>
        link is null ? null : LinkDaSalaCifrado.Reidratar(link.ParaBytes());

    [Fact]
    public void TomarPosse_Disputada_PreservaPosseAnterior()
    {
        SalasDaSessao salas = SalasDaSessao.PorCriar();
        Guid primeira = Guid.NewGuid();
        Guid outra = Guid.NewGuid();
        salas.TomarPosse(primeira, Agora).Should().BeTrue();
        salas.TomarPosse(outra, Agora.AddMinutes(1)).Should().BeFalse();
        salas.PosseVale(primeira, Agora.AddMinutes(1)).Should().BeTrue();
        salas.PosseVale(outra, Agora.AddMinutes(1)).Should().BeFalse();
        salas.PosseAte.Should().Be(Agora.AddMinutes(2));
    }

    [Fact]
    public void TomarPosse_Vencida_PermiteOutraPosse()
    {
        SalasDaSessao salas = SalasDaSessao.PorCriar();
        Guid primeira = Guid.NewGuid();
        Guid outra = Guid.NewGuid();
        salas.TomarPosse(primeira, Agora).Should().BeTrue();
        salas.PosseVale(primeira, Agora.AddMinutes(2)).Should().BeFalse();
        salas.TomarPosse(outra, Agora.AddMinutes(2)).Should().BeTrue();
        salas.PosseVale(outra, Agora.AddMinutes(2)).Should().BeTrue();
    }

    [Fact]
    public void LiberarPosse_DeOutraPosse_PreservaAteQueSejaLiberada()
    {
        SalasDaSessao salas = SalasDaSessao.PorCriar();
        Guid posse = Guid.NewGuid();
        salas.TomarPosse(posse, Agora).Should().BeTrue();
        salas.LiberarPosse(Guid.NewGuid());
        salas.PosseVale(posse, Agora).Should().BeTrue();
        salas.LiberarPosse(posse);
        salas.PosseId.Should().BeNull();
        salas.PosseAte.Should().BeNull();
        salas.TomarPosse(Guid.NewGuid(), Agora).Should().BeTrue();
    }

    [Fact]
    public void ReconfigurarECancelar_MesmoSemTransicao_AumentamRevisao()
    {
        SalasDaSessao salas = SalasDaSessao.PorCriar();
        salas.Revisao.Should().Be(1);
        salas.Reconfigurar();
        salas.Cancelar();
        salas.Cancelar();
        salas.Revisao.Should().Be(4);
        salas.Entrevista.Situacao.Should().Be(SituacaoDaSala.Cancelada);
        salas.Discussao.Situacao.Should().Be(SituacaoDaSala.Cancelada);
        salas.ToString().Should().Be("SalasDaSessao");
    }

    [Fact]
    public void AtualizarSalas_Presencial_NaoCriaSalas()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        sessao.AtualizarSalas(true);
        sessao.AtualizarSalas(false);
        sessao.Salas.Should().BeNull();
    }

    [Fact]
    public void AtualizarSalas_VideoconferenciaSemPessoas_NaoCriaSalas()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.AtualizarSalas(false);
        sessao.Salas.Should().BeNull();
    }

    [Fact]
    public void AtualizarSalas_ComPessoas_CriaEReconfiguraAmbas()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.AtualizarSalas(true);
        SalasDaSessao salas = sessao.Salas!;
        salas.Entrevista.Situacao.Should().Be(SituacaoDaSala.PorCriar);
        salas.Discussao.Situacao.Should().Be(SituacaoDaSala.PorCriar);
        salas.Entrevista.FalhaDefinitiva(Agora);
        salas.Discussao.FalhaDefinitiva(Agora);
        sessao.AtualizarSalas(true);
        salas.Revisao.Should().Be(2);
        salas.Entrevista.Situacao.Should().Be(SituacaoDaSala.PorCriar);
        salas.Discussao.Situacao.Should().Be(SituacaoDaSala.PorCriar);
    }

    [Fact]
    public void AtualizarSalas_SemPessoas_CancelaAmbas()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.AtualizarSalas(true);
        sessao.AtualizarSalas(false);
        sessao.Salas!.Revisao.Should().Be(2);
        sessao.Salas.Entrevista.Situacao.Should().Be(SituacaoDaSala.Cancelada);
        sessao.Salas.Discussao.Situacao.Should().Be(SituacaoDaSala.Cancelada);
    }
}
