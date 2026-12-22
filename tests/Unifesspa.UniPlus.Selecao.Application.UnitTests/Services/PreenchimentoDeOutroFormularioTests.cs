namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A conferência do preenchimento vale para qualquer formulário da versão publicada, não só para os da inscrição: o de
/// recurso é conferido pela mesma regra, e o que falta na inscrição não é pendência dele.
/// </summary>
public sealed class PreenchimentoDeOutroFormularioTests
{
    private const string Recurso = "RECURSO_DA_CLASSIFICACAO";
    private const string Justificativa = "JUSTIFICATIVA_DO_RECURSO";
    private const string Ciencia = "CIENCIA_DO_RECURSO";

    private static readonly Guid ProcessoId = Guid.CreateVersion7();
    private static readonly DateOnly DiaDoEnvio = new(2027, 1, 27);

    private readonly ConfiguracaoPublicada _publicada = FormularioDaInscricaoDeTeste.ConfiguracaoCom(
        new("INSCRICAO", Obrigatorio: true, ["NOME"], ["VERACIDADE"]),
        new(Recurso, Obrigatorio: false, [Justificativa], [Ciencia]));

    private FormularioProcesso FormularioDoRecurso => _publicada.Coleta.Formularios.Single(static f => f.Codigo.Valor == Recurso);

    [Fact(DisplayName = "A versão admite no recurso só as respostas e os termos do formulário de recurso")]
    public void Admitidas_FormularioDeRecurso_SoOQueElePergunta()
    {
        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(_publicada, [FormularioDoRecurso]);

        admitidas.Definicoes.Keys.Should().Equal(Justificativa);
        admitidas.DoNivelSuperior.Should().Equal(Justificativa);
        admitidas.Termos.Keys.Should().Equal(new TermoNoFormulario(Recurso, Ciencia));
        admitidas.Formularios.FormularioDoDado(Justificativa).Should().Be(Recurso);
        admitidas.Formularios.FormularioDoDado("NOME").Should().BeNull();
    }

    [Fact(DisplayName = "O recurso sem resposta e sem aceite é recusado só pelo que o formulário de recurso exige")]
    public async Task Veredito_RecursoVazio_RecusaSoOQueElePergunta()
    {
        IReadOnlyList<FieldError> recusas = await ConferirAsync([], []);

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            (Justificativa, InscricaoErrorCodes.ItemObrigatorioAusente),
            ($"{Recurso}:{Ciencia}", InscricaoErrorCodes.TermoNaoAceito));
        recusas.Should().OnlyContain(static r => !r.Error.Message.Contains("inscrição", StringComparison.OrdinalIgnoreCase));
    }

    [Fact(DisplayName = "O recurso respondido e com o termo aceito passa, mesmo sem nenhuma resposta da inscrição")]
    public async Task Veredito_RecursoPreenchido_NaoRecusa()
    {
        TermoAdmitido termo = ContextoDaVersaoFixadaResolver.Admitidas(_publicada, [FormularioDoRecurso]).Termos.Values.Single();

        IReadOnlyList<FieldError> recusas = await ConferirAsync(
            new() { [Justificativa] = JsonSerializer.SerializeToElement("Peço a revisão da nota de redação.") },
            [new AceiteDeTermo(Recurso, Ciencia, termo.VersaoId, termo.HashVersao)]);

        recusas.Should().BeEmpty();
    }

    private async Task<IReadOnlyList<FieldError>> ConferirAsync(Dictionary<string, JsonElement> respostas, IReadOnlyList<AceiteDeTermo> aceites)
    {
        ConfiguracaoAvaliavel configuracao = await ConfiguracaoDoRecursoAsync();
        AvaliacaoFormulario avaliada = AvaliacaoDaInscricao.AvaliarFormulario(configuracao, Entrada(configuracao, respostas));

        return VeredictoDeSubmissao.Avaliar(
            AvaliacaoDaInscricao.DosFormulariosAvaliados(configuracao, avaliada),
            ContextoDaVersaoFixadaResolver.Admitidas(_publicada, [FormularioDoRecurso]).Termos, aceites, DiaDoEnvio);
    }

    private async Task<ConfiguracaoAvaliavel> ConfiguracaoDoRecursoAsync()
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        (VersaoConfiguracao versao, _) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        DivulgacaoDeTeste.ConfigurarVersao(processos, codecs, versao, _publicada);
        Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(processos, codecs)
            .ResolverAsync(versao.Id, ProcessoId, null, null, CancellationToken.None);

        return contexto.Value!.Configuracao with { FormulariosAvaliados = [FormularioDoRecurso] };
    }

    private static EntradaDaAvaliacaoDaInscricao Entrada(ConfiguracaoAvaliavel configuracao, Dictionary<string, JsonElement> respostas) => new(
        respostas,
        new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal),
        new Dictionary<string, DadoResolvido>(StringComparer.Ordinal),
        AvaliacaoDaInscricao.CodigosDasPaginasAvaliadas(configuracao),
        Envio: null, Apresentacoes: EntradaDaAvaliacaoDaInscricao.SemApresentacoes, NaFaseDaInscricao: false);
}
