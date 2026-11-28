namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Quem corrige lê primeiro a causa que orienta: a identificação do processo vem antes da conformidade por item, e o que o
/// processo diz de si vem antes do conjunto que as declarações formam. O processo já publicado não volta a ser publicado.
/// </summary>
public sealed class OrdemDasRecusasDaConferenciaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private const string CodigoDoPeriodoInvertido = "FaseCronograma.JanelaInvertida";

    private static FaseCronograma FaseComPeriodoInvertido() =>
        FaseReidratadaBuilder.De(new ModeloDeFase("FASE_DO_PERIODO", 99).Criar()).ComPeriodo(Agora, Agora.AddDays(-1)).Montar();

    private static string[] Codigos(ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao) =>
        [.. ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, CadastrosDeTeste.Para(processo)).Errors.Select(static causa => causa.Error.Code)];

    [Fact(DisplayName = "A identificação do processo vem antes da conformidade por item")]
    public void Identificacao_VemAntesDaConformidadePorItem()
    {
        ProcessoSeletivo semEtapas = ProcessoSeletivo.Criar(
            "Processo incompleto", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.CreateVersion7(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

        string[] codigos = Codigos(semEtapas, ConfiguracaoLidaBuilder.Do(semEtapas).SemIdentificador().Montar());

        codigos.Should().StartWith(ProcessoSeletivoErrorCodes.IdentificadorLegivelAusente);
        codigos.Should().Contain("ProcessoSeletivo.ConformidadeInsuficiente");
        Array.IndexOf(codigos, "ProcessoSeletivo.ConformidadeInsuficiente").Should().BeGreaterThan(0);
    }

    [Fact(DisplayName = "A recusa de uma fase que o processo declarou vem antes da ordem repetida do conjunto")]
    public void DeclaracaoDaFase_VemAntesDoConjunto()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        EtapaProcesso existente = processo.Etapas.First();
        EtapaProcesso repetida = ApoioDeEtapaReidratada.DeProvaObjetiva(
            Guid.CreateVersion7(), "Outra prova", existente.Ordem, existente.FaseCodigo!, 1m);
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo).ComEtapa(repetida).ComFase(FaseComPeriodoInvertido()).Montar();

        string[] codigos = Codigos(processo, lida);

        codigos.Should().Contain([CodigoDoPeriodoInvertido, "ProcessoSeletivo.OrdemEtapaDuplicada"]);
        Array.IndexOf(codigos, CodigoDoPeriodoInvertido).Should().BeLessThan(Array.IndexOf(codigos, "ProcessoSeletivo.OrdemEtapaDuplicada"));
    }

    [Fact(DisplayName = "Publicar o que já está publicado recusa só com a transição inválida, mesmo com a configuração inválida")]
    public void Publicar_JaPublicado_RecusaComTransicaoInvalida()
    {
        ProcessoSeletivo publicado = ProcessoEmEdicaoDeTeste.Publicado(out _);

        ConfiguracaoDeclarada invalida = ConfiguracaoLidaBuilder.Do(publicado).SemIdentificador().Montar();

        Result<VersaoConfiguracao> resultado = publicado.Publicar(
            new CenarioDeCongelamento { Dados = DadosDoEdital(), Documento = new DocumentoCongelado(Bytes(), "1.1", "canonical-json/sha256@v1", new string('a', 64)), Relogio = new RelogioFixo(Agora) },
            invalida,
            CadastrosDeTeste.Para(publicado));

        resultado.Errors.Select(static causa => causa.Error.Code).Should().Equal("ProcessoSeletivo.TransicaoInvalida");
    }

    private static byte[] Bytes() => Encoding.UTF8.GetBytes(new JsonObject { ["status"] = "ok" }.ToJsonString());

    private static DadosEdital DadosDoEdital() => DadosEdital.Criar(
        "001/2026",
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)),
        new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)),
        Guid.CreateVersion7()).Value!;
}
