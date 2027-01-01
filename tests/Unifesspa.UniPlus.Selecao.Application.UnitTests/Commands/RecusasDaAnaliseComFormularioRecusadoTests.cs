namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Quando a leitura recusa um formulário do documento, a análise e o envio ainda acusam como inexistente o formulário que o recurso
/// da fase e o documento exigido citam e o documento não traz: a recusa de um formulário não esconde a falta de outro. O formulário
/// recusado sem código fica só nos testes de domínio, porque a conferência da forma o barra antes de a leitura chegar.
/// </summary>
public sealed class RecusasDaAnaliseComFormularioRecusadoTests
{
    [Fact(DisplayName = "A análise devolve a recusa da fase do formulário acrescentado fora do cronograma e a inexistência do formulário que o recurso e o documento exigido citam e o documento não traz")]
    public async Task Analisar_FormularioDeFaseForaDoCronograma_DevolveARecusaDaFaseEAsInexistenciasDoCitado()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = DocumentoComFormularioDeFaseForaDoCronograma(cenario);

        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(enviado);

        resultado.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/formularios/{PosicaoDoFormularioAcrescentado(enviado)}/faseChave", FormularioProcessoErrorCodes.FaseForaDoCronograma),
            ("/cronograma/fases/0/regraRecurso/formularioCodigo", FormularioDoRecursoErrorCodes.Inexistente),
            ("/documentosExigidos/exigencias/0/formularioCodigo", FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente));
    }

    [Fact(DisplayName = "O envio da retificação devolve a recusa da fase do formulário acrescentado fora do cronograma e a inexistência do formulário que o recurso e o documento exigido citam e o documento não traz")]
    public async Task Retificar_FormularioDeFaseForaDoCronograma_DevolveARecusaDaFaseEAsInexistenciasDoCitado()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        JsonObject enviado = DocumentoComFormularioDeFaseForaDoCronograma(cenario);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/formularios/{PosicaoDoFormularioAcrescentado(enviado)}/faseChave", FormularioProcessoErrorCodes.FaseForaDoCronograma),
            ("/cronograma/fases/0/regraRecurso/formularioCodigo", FormularioDoRecursoErrorCodes.Inexistente),
            ("/documentosExigidos/exigencias/0/formularioCodigo", FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente));
    }

    // O formulário acrescentado está ligado a uma fase fora do cronograma. O documento deixa de enviar o formulário que o recurso da
    // fase publicada cita, e a foto passa a citar o mesmo: a retificação não troca o formulário do recurso de fase publicada.
    private static JsonObject DocumentoComFormularioDeFaseForaDoCronograma(CenarioDasExigenciasNaRetificacao cenario)
    {
        JsonObject enviado = FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: false, somenteFoto: true,
            situacaoDaFoto: FotoERgReunidosDeTeste.SituacaoDaFoto.ValidaNoFormularioDaFamilia,
            defeito: FotoERgReunidosDeTeste.DefeitoDoFormulario.FaseForaDoCronograma);
        string codigoNaoEnviado = enviado["cronograma"]!["fases"]![0]!["regraRecurso"]!["formularioCodigo"]!.GetValue<string>();
        JsonArray formularios = enviado["formularios"]!.AsArray();
        formularios.Remove(formularios.Single(formulario => formulario!["codigo"]!.GetValue<string>() == codigoNaoEnviado));
        ((JsonObject)formularios[PosicaoDoFormularioAcrescentado(enviado)]!).Remove("grupos");
        enviado["documentosExigidos"]!["exigencias"]![0]!["formularioCodigo"] = codigoNaoEnviado;
        return enviado;
    }

    private static int PosicaoDoFormularioAcrescentado(JsonObject enviado) => enviado["formularios"]!.AsArray().Count - 1;
}
