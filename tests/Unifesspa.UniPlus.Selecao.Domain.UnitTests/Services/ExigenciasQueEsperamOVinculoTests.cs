namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaAvaliacaoDosDocumentos;

/// <summary>
/// A recusa do envio enquanto não se verificou se a pessoa tem vínculo ativo de graduação e algum documento depende disso.
/// </summary>
public sealed class ExigenciasQueEsperamOVinculoTests
{
    private const string Vinculo = ExigenciasDoVinculoAtivo.CodigoDoDado;
    private const string SemDecisao = PreenchimentoDaConvocacaoErrorCodes.ExigenciaSemDecisao;
    private const string NaoVerificado = PreenchimentoDaConvocacaoErrorCodes.VinculoNaoVerificado;

    [Fact(DisplayName = "Só falta a verificação do vínculo: uma recusa só, sem campo, por mais documentos que dependam dela")]
    public void SoFaltaOVinculo_UmaRecusaSemCampo()
    {
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([Regra(QueDependeDe(Vinculo)), Regra(QueDependeDe(Vinculo))]);

        FieldError recusa = Recusas(configuracao).Should().ContainSingle().Subject;

        recusa.Field.Should().BeNull();
        recusa.Error.Code.Should().Be(NaoVerificado);
        recusa.Error.Message.Should().Contain("Verificar de novo");
    }

    [Theory(DisplayName = "Com o vínculo verificado, com ou sem vínculo, a recusa não sai")]
    [InlineData(true)]
    [InlineData(false)]
    public void VinculoVerificado_NaoRecusa(bool possui)
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(QueDependeDe(Vinculo));
        Dictionary<string, DadoResolvido> verificado = new() { [Vinculo] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(possui)) };

        ExigenciasSemDecisao.Recusas(
            configuracao, Avaliar(configuracao, Respostas(), naFaseDaInscricao: false, conhecidos: verificado), []).Should().BeEmpty();
    }

    [Fact(DisplayName = "O mesmo documento espera o vínculo e outro dado: saem as duas recusas, a do vínculo por último")]
    public void FaltaOutroDadoNoMesmoDocumento_SaemAsDuas()
    {
        DocumentoExigido documento = Condicional(FaseDaHabilitacao, (Vinculo, true), (ModalidadeDaConvocacao, true));

        Codigos(Recusas(Configuracao(documento))).Should().Equal(SemDecisao, NaoVerificado);
    }

    [Fact(DisplayName = "Um documento espera o vínculo e outro espera outro dado: cada um com a sua recusa, a do vínculo por último")]
    public void OutroDocumentoEsperaOutroDado_SaemAsDuas()
    {
        DocumentoExigido deOutroDado = QueDependeDe(ModalidadeDaConvocacao);

        IReadOnlyList<FieldError> recusas = Recusas(ComRegrasSemGrupo([Regra(QueDependeDe(Vinculo)), Regra(deOutroDado)]));

        Codigos(recusas).Should().Equal(SemDecisao, NaoVerificado);
        recusas[0].Field.Should().Be($"documentos.{deOutroDado.Id}");
    }

    [Fact(DisplayName = "O outro dado que falta já foi recusado no campo dele: sai só a do vínculo")]
    public void OutroDadoJaRecusado_SaiSoADoVinculo()
    {
        DocumentoExigido documento = Condicional(FaseDaInscricao, (Vinculo, true), (BaixaRenda, true));

        Codigos(Recusas(Configuracao(documento), recusados: [BaixaRenda])).Should().Equal(NaoVerificado);
    }

    [Fact(DisplayName = "O outro dado já afasta a exigência: a falta da verificação não impede o envio")]
    public void OutroDadoAfastaAExigencia_NaoRecusa()
    {
        DocumentoExigido documento = Condicional(FaseDaInscricao, (Vinculo, true), (BaixaRenda, true));

        Recusas(Configuracao(documento), respostas: Respostas((BaixaRenda, false))).Should().BeEmpty();
    }

    [Fact(DisplayName = "No grupo em que basta um, o documento enviado dispensa o que espera o vínculo")]
    public void GrupoAtendido_NaoRecusa()
    {
        DocumentoExigido enviado = Geral();
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([UmDosDois(enviado, Condicional(FaseDaInscricao, (Vinculo, true)))]);

        Recusas(configuracao, apresentacoes: Enviados(enviado)).Should().BeEmpty();
        Codigos(Recusas(configuracao)).Should().Equal(NaoVerificado);
    }

    [Fact(DisplayName = "Exigência por pessoa que espera o vínculo: uma recusa só, e não uma por pessoa")]
    public void PorPessoa_UmaRecusaSo()
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(QueDependeDe(Vinculo), repetePorFamilia: true);

        Codigos(Recusas(configuracao, membros: Membros(("m1", true), ("m2", false)))).Should().Equal(NaoVerificado);
    }

    [Fact(DisplayName = "Exigência por pessoa que também espera um dado da pessoa: só quem não tem o dado ganha a recusa própria")]
    public void PorPessoa_OutroDadoDeUmaSo()
    {
        DocumentoExigido documento = Condicional(FaseDaInscricao, (Vinculo, true), (RendaDoMembro, true));
        OcorrenciaRespondida[] membros = [new("m1", Respostas((RendaDoMembro, true))), new("m2", Respostas())];

        IReadOnlyList<FieldError> recusas = Recusas(Configuracao(documento, repetePorFamilia: true), membros: membros);

        Codigos(recusas).Should().Equal(SemDecisao, NaoVerificado);
        recusas[0].Field.Should().Be($"documentos.{documento.Id}.m2");
    }

    private static IReadOnlyList<FieldError> Recusas(
        ConfiguracaoAvaliavel configuracao, Dictionary<string, JsonElement>? respostas = null, IReadOnlyList<OcorrenciaRespondida>? membros = null,
        string[]? recusados = null, IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>? apresentacoes = null) =>
        ExigenciasSemDecisao.Recusas(
            configuracao, Avaliar(configuracao, respostas ?? Respostas(), membros, naFaseDaInscricao: false, apresentacoes),
            [.. (recusados ?? []).Select(static campo => new FieldError(campo, new DomainError("outra", "outra recusa")))]);

    private static IEnumerable<string> Codigos(IReadOnlyList<FieldError> recusas) => recusas.Select(static r => r.Error.Code);

    private static DocumentoExigido QueDependeDe(string dado) => Condicional(FaseDaHabilitacao, (dado, true));

    private static RegraDeComprovacao Regra(DocumentoExigido documento) => RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!;

    private static RegraDeComprovacao UmDosDois(DocumentoExigido primeiro, DocumentoExigido segundo) => RegraDeComprovacao.CriarGrupo(
        new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [Regra(primeiro), Regra(segundo)]).Value!;
}
