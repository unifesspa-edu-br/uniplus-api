namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosAvisosDasExigencias;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ConferenciaDaExigenciaDeEnvioTests;

public sealed class AvisosDoEnvioUnicoTests
{
    [Fact(DisplayName = "Duas exigências gerais do mesmo tipo geram um aviso, na declarada depois")]
    public void Avisos_DuasGeraisDoMesmoTipo_AvisaNaDeclaradaDepois()
    {
        DocumentoExigido primeira = Exigencia("primeira");
        DocumentoExigido segunda = Exigencia("segunda");

        Avisos([primeira, segunda], [Regra(primeira), Regra(segunda)]).Should().ContainSingle().Which.Should().BeEquivalentTo(new AvisoConformidade(
            CodigosDeAvisoDeConformidade.ExigenciaDoMesmoTipoSemEnvioUnico,
            DimensaoConformidade.ExigenciasDocumentais,
            "As exigências \"DOCUMENTO\" (primeira) e \"DOCUMENTO\" (segunda) pedem o mesmo tipo de documento, e a pessoa pode ter de enviá-lo duas vezes. "
            + "Se for o mesmo documento, indique na exigência \"DOCUMENTO\" (segunda) que ela usa o arquivo enviado em \"DOCUMENTO\" (primeira)."));
    }

    [Fact(DisplayName = "A origem sugerida não é uma que também recebe aviso")]
    public void Avisos_OrigemQueTambemSeriaAvisada_NaoESugerida()
    {
        DocumentoExigido primeira = Exigencia("primeira");
        DocumentoExigido segunda = Exigencia("segunda");
        DocumentoExigido duasApresentacoes = Exigencia("duas");

        string[] mensagens = Mensagens([primeira, segunda, duasApresentacoes], [Regra(primeira), Regra(segunda), Regra(duasApresentacoes, quantidade: 2)]);

        mensagens.Should().HaveCount(2).And.OnlyContain(static mensagem => mensagem.EndsWith("o arquivo enviado em \"DOCUMENTO\" (duas).", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Seguida a sugestão, o aviso some e a conferência do vínculo não recusa")]
    public void Avisos_SeguidaASugestao_SomeESemRecusa()
    {
        DocumentoExigido primeira = Exigencia("primeira");
        DocumentoExigido segunda = Exigencia("segunda");
        Mensagens([primeira, segunda], [Regra(primeira), Regra(segunda)]).Should().ContainSingle().Which.Should()
            .EndWith("indique na exigência \"DOCUMENTO\" (segunda) que ela usa o arquivo enviado em \"DOCUMENTO\" (primeira).");
        DocumentoExigido seguida = Exigencia("segunda", envio: "primeira");
        RegraDeComprovacao[] regras = [Regra(primeira), Regra(seguida)];

        Mensagens([primeira, seguida], regras).Should().BeEmpty();
        ConferenciaDaExigenciaDeEnvio.Conferir([primeira, seguida], regras, [Habilitacao, ConferenciaDaExigenciaDeEnvioTests.Inscricao]).Should().BeEmpty();
    }

    [Fact(DisplayName = "A exigência que já recebe o arquivo de outra não é avisada; a terceira é orientada a usar o dela")]
    public void Avisos_ExigenciaQueJaRecebeOArquivoDeOutra_NaoPassaAUsarDeUmaTerceira()
    {
        DocumentoExigido primeira = Exigencia("primeira");
        DocumentoExigido segunda = Exigencia("segunda");
        DocumentoExigido dependente = Exigencia("dependente", envio: "segunda", condicional: true);

        Mensagens([primeira, segunda, dependente], [Regra(primeira), Regra(segunda), Regra(dependente)])
            .Should().ContainSingle().Which.Should().EndWith("indique na exigência \"DOCUMENTO\" (primeira) que ela usa o arquivo enviado em \"DOCUMENTO\" (segunda).");
    }

    [Fact(DisplayName = "Não avisa onde o vínculo seria recusado: outro tipo, outro formulário, inscrição e envio por membro")]
    public void Avisos_OndeOVinculoSeriaRecusado_NaoAvisa()
    {
        DocumentoExigido geral = Exigencia("geral");
        DocumentoExigido deOutroTipo = Exigencia("de_outro_tipo", tipo: Guid.CreateVersion7());
        DocumentoExigido deOutroFormulario = Exigencia("de_outro_formulario", papel: PapelDoFormularioDeTeste.IsencaoTaxa);
        DocumentoExigido daInscricao = Exigencia("da_inscricao", fase: ConferenciaDaExigenciaDeEnvioTests.Inscricao, condicional: true);
        DocumentoExigido porMembro = Exigencia("por_membro", condicional: true);

        Mensagens(
            [geral, deOutroTipo, deOutroFormulario, daInscricao, porMembro],
            [Regra(geral), Regra(deOutroTipo), Regra(deOutroFormulario), Regra(daInscricao), .. ComAsContidas(Grupo(Regra(porMembro), repeticao: "membros"))])
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "Com exigência que a leitura recusou, não avisa")]
    public void Avisos_LeituraIncompletaDasExigencias_NaoAvisa()
    {
        DocumentoExigido primeira = Exigencia("primeira");
        DocumentoExigido segunda = Exigencia("segunda");
        ConfiguracaoDeclarada configuracao = Configuracao([Habilitacao], [primeira, segunda], [Regra(primeira), Regra(segunda)],
            origem: ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste.ComPartesRecusadas("documentosExigidos.exigencias"));

        AvisosDoEnvioUnico.Da(configuracao, CronogramaDoProcesso.Do([Habilitacao])).Should().BeEmpty();
    }

    private static IReadOnlyList<AvisoConformidade> Avisos(IReadOnlyList<DocumentoExigido> exigencias, IReadOnlyList<RegraDeComprovacao> regras) =>
        AvisosDoEnvioUnico.Da(Configuracao([Habilitacao, ConferenciaDaExigenciaDeEnvioTests.Inscricao], exigencias, regras), CronogramaDoProcesso.Do([Habilitacao, ConferenciaDaExigenciaDeEnvioTests.Inscricao]));

    private static string[] Mensagens(IReadOnlyList<DocumentoExigido> exigencias, IReadOnlyList<RegraDeComprovacao> regras) =>
        [.. Avisos(exigencias, regras).Select(static aviso => aviso.Mensagem)];
}
