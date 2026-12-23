namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RegistroDoPreenchimentoDaConvocacaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "O primeiro envio marca quando e por quem, e o novo envio conserva a marca")]
    public void MarcarEnviado_DoisEnvios_ConservaOPrimeiro()
    {
        PreenchimentoDoFormularioRecord registro = RegistroDoPreenchimentoDaConvocacao.Novo(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "HABILITACAO", Inicio);

        RegistroDoPreenchimentoDaConvocacao.MarcarEnviado(registro, Enviado(Inicio.AddDays(1)));
        RegistroDoPreenchimentoDaConvocacao.MarcarEnviado(registro, Enviado(Inicio.AddDays(2)));

        (registro.Situacao, registro.EnviadoEm, registro.EnviadoPor)
            .Should().Be((SituacaoDoPreenchimento.Enviado, (DateTimeOffset?)Inicio.AddDays(1), "conta-ficticia"));
    }

    [Fact(DisplayName = "O envio grava o município com o nome conferido, e o rascunho não")]
    public void ConteudoParaGravar_SoOEnvioLevaONomeDoMunicipio()
    {
        ConteudoParaGravar.Da(Enviado(Inicio.AddDays(1))).MunicipioComNome.Should().BeTrue();
        ConteudoParaGravar.Da(Aberto()).MunicipioComNome.Should().BeFalse();
    }

    private static PreenchimentoDaConvocacao Enviado(DateTimeOffset instante)
    {
        PreenchimentoDaConvocacao preenchimento = Aberto();
        preenchimento.Enviar(Vazio(), RespostasAdmitidasDeTeste.ComFormularioDoCpf(),
            new ApuracaoDoEnvio(FormularioDeTeste.AvaliacaoSemOcultos, new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), []),
            new(new(Inicio, Inicio.AddDays(8)), instante, TimeZoneInfo.Utc)).IsSuccess.Should().BeTrue();
        return preenchimento;
    }

    private static PreenchimentoDaConvocacao Aberto()
    {
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(Guid.CreateVersion7(), Vazio(),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio);
        Inscricao inscricao = Inscricao.Reidratar(Guid.CreateVersion7(), Guid.CreateVersion7(),
            TitularDaInscricao.Reidratar(PersonasDeTeste.KevinCarvalho, "conta-ficticia", "emissor-ficticio"),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "00000001", null), formulario, 1, new DatasDeGravacaoDaInscricao(Inicio, null));
        return PreenchimentoDaConvocacao.Abrir(inscricao,
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "fase_habilitacao", new("LB_EP", "Baixa renda e escola pública")),
            "HABILITACAO", Vazio(), [], RespostasAdmitidasDeTeste.ComFormularioDoCpf());
    }

    private static PreenchimentoDoCandidato Vazio() => PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
        new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);
}
