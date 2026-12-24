namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

public sealed class BancaComSessoesTests
{
    [Theory(DisplayName = "Marca sessões a banca de etapa que recebe convocados, por ato individual ou por votação")]
    [InlineData(PapelDaBanca.AvaliaOMerito, ModoDeDeliberacao.AtoIndividual, true)]
    [InlineData(PapelDaBanca.AvaliaOMerito, ModoDeDeliberacao.ColegiadaComVotacao, true)]
    [InlineData(PapelDaBanca.ConfereEPedeReenvio, ModoDeDeliberacao.AtoIndividual, true)]
    [InlineData(PapelDaBanca.JulgaAPrimeiraInstancia, ModoDeDeliberacao.ColegiadaComVotacao, false)]
    [InlineData(PapelDaBanca.ImportaAsNotasDoInep, ModoDeDeliberacao.AtoIndividual, false)]
    public void NaConfiguracao_CadaPapel_AceitaQuemRecebeConvocados(PapelDaBanca papel, ModoDeDeliberacao modo, bool aceita)
    {
        BancaDaEtapa banca = Banca(papel, modo);

        (BancaComSessoes.NaConfiguracao(BancaQueAvaliaCadastrosDeTeste.Configuracao(banca), banca.Id) is not null).Should().Be(aceita);
    }

    [Fact]
    public void NaConfiguracao_BancaDaFase_NaoMarcaSessoes()
    {
        ConfiguracaoPublicada configuracao = BancaQueAvaliaCadastrosDeTeste.Configuracao(BancaQueAvaliaCadastrosDeTeste.Criar());
        Guid bancaDaFase = configuracao.Cronograma.CronogramaFases.Single().BancasRequeridas.Single().Id;

        BancaComSessoes.NaConfiguracao(configuracao, bancaDaFase).Should().BeNull();
    }

    [Fact]
    public void FormaDeclarada_ComESemSessao_DevolveAFormaOuNulo()
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar();
        ConfiguracaoPublicada configuracao = BancaQueAvaliaCadastrosDeTeste.Configuracao(banca);
        BancaComSessoes.FormaDeclarada(configuracao, banca.Id).Should().BeNull();

        banca.DeclararSessaoELiberacao(SessaoDaBanca.Criar("PRESENCIAL", "Sala 3", null, "banca").Value!, null);

        BancaComSessoes.FormaDeclarada(configuracao, banca.Id).Should().Be(FormaDaSessao.Presencial);
    }

    [Fact(DisplayName = "O ato da agenda exige a banca na fase e na etapa, e não exige a forma da sessão")]
    public void DaAgendaDasBancas_LugarDaBanca_ResolveSoNoLugarDela()
    {
        BancaDaEtapa banca = Banca(PapelDaBanca.ConfereEPedeReenvio, ModoDeDeliberacao.AtoIndividual);
        ConfiguracaoVigente vigente = Vigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(banca));
        Guid faseId = vigente.Configuracao.Cronograma.CronogramaFases.Single().Id;
        Guid etapaId = vigente.Configuracao.Avaliacao.Etapas.Single().Id;

        AtoAutorizadoDaBanca ato = AtoAutorizadoDaBanca.DaAgendaDasBancas(vigente, faseId, etapaId, banca.Id)!;

        (ato.Vinculos.BancaId, ato.RecusaPorConfiguracaoAlterada(vigente.VersaoConfiguracaoId)).Should().Be((banca.Id, null));
        AtoAutorizadoDaBanca.DaAgendaDasBancas(vigente, Guid.CreateVersion7(), etapaId, banca.Id).Should().BeNull();
        AtoAutorizadoDaBanca.DaAgendaDasBancas(vigente, faseId, Guid.CreateVersion7(), banca.Id).Should().BeNull();
        AtoAutorizadoDaBanca.DaAgendaDasBancas(vigente, faseId, etapaId, Guid.CreateVersion7()).Should().BeNull();
    }

    private static BancaDaEtapa Banca(PapelDaBanca papel, ModoDeDeliberacao modo) => BancaDaEtapa.Criar(Chave("banca_da_etapa"),
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Entrevista, papel), BancaQueAvaliaCadastrosDeTeste.Criar(modo: modo).RegraDeDeliberacao);

    private static ConfiguracaoVigente Vigente(ConfiguracaoPublicada configuracao) => new(Guid.CreateVersion7(), 1, configuracao,
        DadosEdital.Criar("001/2026", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
        new Dictionary<string, TipoDeAtoCongelado>(), new Dictionary<string, DadoDerivadoCongelado>(), null!);
}
