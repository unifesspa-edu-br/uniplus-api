namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta.DocumentoDaColetaEDasExigenciasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

/// <summary>
/// Um documento exigido recusado na leitura corta a folha que o cita e o grupo de comprovação inteiro junto, e as regras
/// adotadas perdem o grupo pelo qual os documentos se repetem. A conferência dos gatilhos não deve acusar os outros
/// documentos por causa do erro de um; quem de fato não se repete pelo grupo continua recusado.
/// </summary>
public sealed class ConferenciaDosGatilhosComRegraDeComprovacaoCortadaTests
{
    private const string Familia = "COMPOSICAO_FAMILIAR";
    private const string Foto = "foto";
    private const string Rg = "rg_cada_membro";
    private const string FaseInexistente = "fase_que_nao_existe";

    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    private static readonly JsonElement Verdadeiro = JsonSerializer.SerializeToElement(true);

    private static readonly ExigenciaNoDocumento[] FotoComFaseInexistenteERgComDadoDeMembro =
    [
        Exigencia(0, Foto, fase: FaseInexistente),
        Exigencia(1, Rg).Condicional([Condicao(RendaDoMembro, "IGUAL", Verdadeiro)]),
    ];

    [Fact(DisplayName = "Um documento da regra recusado na leitura não recusa os outros pela repetição")]
    public void DocumentoDaRegraRecusadoNaLeitura_NaoRecusaOsOutros()
    {
        ConfiguracaoDeclarada configuracao = LerCom(GrupoQueRepete(), FotoComFaseInexistenteERgComDadoDeMembro);

        Conferir(configuracao).Should().BeEmpty();
        RecusasDasExigencias(configuracao).Should().Equal(("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "O documento recusado por tipo inexistente também não recusa os outros pela repetição")]
    public void DocumentoRecusadoPorTipoInexistente_NaoRecusaOsOutros()
    {
        ExigenciaNoDocumento[] exigencias = [Exigencia(0, Foto) with { TipoDocumentoCodigo = "tipo_que_nao_existe" }, .. FotoComFaseInexistenteERgComDadoDeMembro[1..]];
        ConfiguracaoDeclarada configuracao = LerCom(GrupoQueRepete(), exigencias);

        Conferir(configuracao).Should().BeEmpty();
        RecusasDasExigencias(configuracao).Should().Equal(("/documentosExigidos/exigencias/0/tipoDocumentoCodigo", ProcessoSeletivoErrorCodes.TipoDocumentoDoVinculoNaoEncontrado));
    }

    [Fact(DisplayName = "A repetição declarada na regra da folha sobrevive ao grupo cortado e não recusa os outros")]
    public void RepeticaoDeclaradaNaFolha_SobreviveAoGrupoCortado()
    {
        RegraDeComprovacaoNoDocumento regra = ExigenciasLidasDeTeste.Grupo(
            0, FormaDeComprovacao.TodosOsItens, Folha(0, Foto), Folha(1, Rg) with { GrupoDoFormularioParaRepeticao = Familia });
        ConfiguracaoDeclarada configuracao = LerCom(regra, FotoComFaseInexistenteERgComDadoDeMembro);

        Conferir(configuracao).Should().BeEmpty();
        RecusasDasExigencias(configuracao).Should().Equal(("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "Quem cita dado de membro sem se repetir pelo grupo continua recusado, com erro em outro documento da regra")]
    public void DocumentoQueNaoRepeteContinuaRecusado()
    {
        RegraDeComprovacaoNoDocumento regra = ExigenciasLidasDeTeste.Grupo(0, FormaDeComprovacao.TodosOsItens, Folha(0, Foto), Folha(1, Rg));
        ConfiguracaoDeclarada configuracao = LerCom(regra, FotoComFaseInexistenteERgComDadoDeMembro);

        IReadOnlyList<FieldError> recusas = Conferir(configuracao);

        recusas.Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoExigidoErrorCodes.DadoDeMembroForaDaRepeticao);
        PonteiroNoDocumento.Converter(recusas[0].Field, configuracao.Origem)
            .Should().Be("/documentosExigidos/exigencias/1/condicoes/0/0/codigoDoDado");
        RecusasDasExigencias(configuracao).Should().Equal(("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "Dois erros independentes no mesmo documento de configuração aparecem juntos")]
    public void ErrosIndependentesAparecemJuntos()
    {
        ExigenciaNoDocumento[] exigencias = [Exigencia(0, Foto, fase: FaseInexistente), Exigencia(1, Rg).Condicional([Condicao("dado_desconhecido", "IGUAL", Verdadeiro)])];
        ConfiguracaoDeclarada configuracao = LerCom(GrupoQueRepete(), exigencias);

        IReadOnlyList<FieldError> recusas = Conferir(configuracao);

        recusas.Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso);
        RecusasDasExigencias(configuracao).Should().Equal(("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    private static RegraDeComprovacaoNoDocumento GrupoQueRepete() =>
        ExigenciasLidasDeTeste.Grupo(0, FormaDeComprovacao.TodosOsItens, Folha(0, Foto), Folha(1, Rg)) with { GrupoDoFormularioParaRepeticao = Familia };

    private static ConfiguracaoDeclarada LerCom(RegraDeComprovacaoNoDocumento regra, ExigenciaNoDocumento[] exigencias) =>
        LerConfiguracao([FormularioDaInscricao()], new ExigenciasNoDocumento(exigencias, [regra]));

    private static FormularioNoDocumento FormularioDaInscricao() =>
        DoFormulario(0, ExigenciasLidasDeTeste.Formulario, ExigenciasLidasDeTeste.FaseDeInscricao)
            .ComGrupos(ColetaLidaDeTeste.Grupo(0, Familia, 0, ColetaLidaDeTeste.Item(0, RendaDoMembro, 0)));

    private static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao)
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao, CatalogoDosDadosCitados.Vazio);
        return ConferenciaDosGatilhosDasExigencias.Conferir(conhecimento, GatilhoDaExigencia.DaConfiguracao(configuracao), NenhumDado);
    }

    // O documento de teste traz uma etapa cujo público cita dado fora do catálogo; aqui só interessam as recusas das exigências.
    private static (string? Ponteiro, string Codigo)[] RecusasDasExigencias(ConfiguracaoDeclarada configuracao) =>
        [.. configuracao.Origem.PartesRecusadas
            .Where(static parte => parte.Causa.Field is { } campo && campo.StartsWith("/documentosExigidos/", StringComparison.Ordinal))
            .Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))];
}
