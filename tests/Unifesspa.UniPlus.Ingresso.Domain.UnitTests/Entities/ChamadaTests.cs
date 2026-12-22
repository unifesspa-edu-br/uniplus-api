namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ChamadaTests
{
    private static readonly DateTimeOffset Publicacao = ChamadaDeTeste.Publicacao;
    private readonly TimeProvider _relogio = new FakeTimeProvider(Publicacao);

    [Fact]
    public void Criar_DadosValidos_GuardaProcessoFaseVersaoEPeriodo()
    {
        Guid processo = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        PeriodoDeEnvio periodo = PeriodoDeEnvio.Criar(Publicacao.AddDays(1), Publicacao.AddDays(5)).Value!;

        Chamada chamada = Chamada.Criar(processo, Fase(), versao, 2, periodo, Publicacao).Value!;

        chamada.ProcessoSeletivoId.Should().Be(processo);
        chamada.FaseChave.Should().Be(Fase());
        chamada.VersaoConfiguracaoId.Should().Be(versao);
        chamada.Numero.Should().Be(2);
        chamada.PeriodoDeEnvio.Should().Be(periodo);
        chamada.DataPublicacao.Should().Be(Publicacao);
        chamada.Status.Should().Be(StatusChamada.Agendada);
    }

    [Fact(DisplayName = "Duas chamadas com o mesmo período guardam cada uma a sua cópia")]
    public void Criar_MesmoPeriodoEmDuasChamadas_CadaUmaGuardaCopiaPropria()
    {
        PeriodoDeEnvio periodo = PeriodoDeEnvio.Criar(Publicacao.AddDays(1), Publicacao.AddDays(5)).Value!;

        Chamada primeira = Chamada.Criar(Guid.NewGuid(), Fase(), Guid.NewGuid(), 1, periodo, Publicacao).Value!;
        Chamada segunda = Chamada.Criar(Guid.NewGuid(), Fase(), Guid.NewGuid(), 1, periodo, Publicacao).Value!;

        primeira.PeriodoDeEnvio.Should().Be(periodo).And.NotBeSameAs(periodo).And.NotBeSameAs(segunda.PeriodoDeEnvio);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PeriodoDeEnvio_FimNaoPosteriorAoInicio_Recusa(int horasDepoisDoInicio)
    {
        Result<PeriodoDeEnvio> periodo = PeriodoDeEnvio.Criar(Publicacao, Publicacao.AddHours(horasDepoisDoInicio));

        periodo.Error!.Code.Should().Be(ChamadaErrorCodes.PeriodoInvalido);
    }

    [Fact]
    public void PeriodoDeEnvio_DiferencaMenorQueUmMicrossegundo_Recusa()
    {
        Result<PeriodoDeEnvio> periodo = PeriodoDeEnvio.Criar(Publicacao, Publicacao.AddTicks(5));

        periodo.Error!.Code.Should().Be(ChamadaErrorCodes.PeriodoInvalido);
    }

    [Fact]
    public void PeriodoDeEnvio_InstantesEmOutroFuso_GuardaEmUtc()
    {
        DateTimeOffset inicio = new(2026, 2, 1, 8, 0, 0, TimeSpan.FromHours(-3));

        PeriodoDeEnvio periodo = PeriodoDeEnvio.Criar(inicio, inicio.AddDays(1)).Value!;

        periodo.Inicio.Offset.Should().Be(TimeSpan.Zero);
        periodo.Inicio.Should().Be(inicio);
        periodo.Fim.Offset.Should().Be(TimeSpan.Zero);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Criar_FimDoEnvioNaoPosteriorAPublicacao_Recusa(int diasAposOFim)
    {
        PeriodoDeEnvio periodo = PeriodoDeEnvio.Criar(Publicacao.AddDays(-2), Publicacao).Value!;

        Result<Chamada> chamada = Chamada.Criar(Guid.NewGuid(), Fase(), Guid.NewGuid(), 1, periodo, Publicacao.AddDays(diasAposOFim));

        chamada.Error!.Code.Should().Be(ChamadaErrorCodes.PeriodoInvalido);
    }

    [Theory]
    [InlineData(true, false, "processoSeletivoId")]
    [InlineData(false, true, "versaoConfiguracaoId")]
    public void Criar_IdentificadorVazio_LancaArgumentOutOfRangeException(bool semProcesso, bool semVersao, string parametro)
    {
        Guid processo = semProcesso ? Guid.Empty : Guid.NewGuid();
        Guid versao = semVersao ? Guid.Empty : Guid.NewGuid();

        Action criar = () => Chamada.Criar(processo, Fase(), versao, 1, PeriodoValido(), Publicacao);

        criar.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(parametro);
    }

    [Fact]
    public void Criar_SemAChaveDaFase_LancaArgumentException()
    {
        Action criar = () => Chamada.Criar(Guid.NewGuid(), default, Guid.NewGuid(), 1, PeriodoValido(), Publicacao);

        criar.Should().Throw<ArgumentException>().WithParameterName("faseChave");
    }

    [Fact]
    public void Criar_SemOPeriodoDeEnvio_LancaArgumentNullException()
    {
        Action criar = () => Chamada.Criar(Guid.NewGuid(), Fase(), Guid.NewGuid(), 1, null!, Publicacao);

        criar.Should().Throw<ArgumentNullException>().WithParameterName("periodoDeEnvio");
    }

    [Fact]
    public void Convocar_GrupoInformado_GuardaOfertaEModalidade()
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        GrupoDeVagasDeOrigem grupo = new GrupoDeVagasDeOrigemDeTeste().Construir();

        Convocacao convocacao = Convocar(chamada, Guid.NewGuid(), grupo).Value!;

        convocacao.GrupoDeVagasDeOrigem.Should().Be(grupo);
        convocacao.GrupoDeVagasDeOrigem.OfertaCursoOrigemId.Should().Be(grupo.OfertaCursoOrigemId);
        convocacao.GrupoDeVagasDeOrigem.Oferta.Should().NotBeSameAs(grupo.Oferta);
        chamada.Convocacoes.Should().ContainSingle().Which.Should().BeSameAs(convocacao);
    }

    [Theory]
    [InlineData("GERAL")]
    [InlineData("RESERVA")]
    public void Convocar_InscricaoRepetidaNaChamada_RecusaSemAcrescentar(string codigo)
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        Guid inscricao = Guid.NewGuid();
        Convocacao primeira = Convocar(chamada, inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir()).Value!;

        Result<Convocacao> repetida = Convocar(chamada, inscricao, new GrupoDeVagasDeOrigemDeTeste { ModalidadeCodigo = codigo }.Construir());

        repetida.Error!.Code.Should().Be(ConvocacaoErrorCodes.InscricaoRepetida);
        chamada.Convocacoes.Should().ContainSingle().Which.Should().BeSameAs(primeira);
    }

    [Theory]
    [InlineData("GERAL")]
    [InlineData("RESERVA")]
    public void Convocar_MesmaInscricaoEmOutraChamada_AceitaModalidade(string codigo)
    {
        Guid inscricao = Guid.NewGuid();

        Convocacao primeira = Convocar(new ChamadaDeTeste().Construir(), inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir()).Value!;
        Convocacao segunda = Convocar(new ChamadaDeTeste().Construir(), inscricao,
            new GrupoDeVagasDeOrigemDeTeste { ModalidadeCodigo = codigo }.Construir()).Value!;

        primeira.GrupoDeVagasDeOrigem.Modalidade.Codigo.Should().Be("GERAL");
        segunda.GrupoDeVagasDeOrigem.Modalidade.Codigo.Should().Be(codigo);
    }

    [Fact]
    public void Convocar_ConvocacaoAnteriorExcluida_AceitaInscricao()
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        Guid inscricao = Guid.NewGuid();
        Convocar(chamada, inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir()).Value!.MarkAsDeleted("sistema", Publicacao);

        Result<Convocacao> nova = Convocar(chamada, inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir());

        nova.Value!.InscricaoId.Should().Be(inscricao);
    }

    private static PeriodoDeEnvio PeriodoValido() => PeriodoDeEnvio.Criar(Publicacao.AddDays(1), Publicacao.AddDays(5)).Value!;

    private static ChaveLocal Fase() => ChaveLocal.Criar("habilitacao").Value;

    private Result<Convocacao> Convocar(Chamada chamada, Guid inscricao, GrupoDeVagasDeOrigem grupo) =>
        chamada.Convocar(inscricao, ProtocoloConvocacao.Gerar(1, 1, _relogio), 1, grupo);
}
