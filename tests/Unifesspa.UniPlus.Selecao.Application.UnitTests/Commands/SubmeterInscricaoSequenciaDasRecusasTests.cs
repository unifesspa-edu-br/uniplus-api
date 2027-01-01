namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static EditalComDocumentoPorPessoaDeTeste;
using static FormularioDoEnvioDeTeste;
using static SubmeterDeTeste;

/// <summary>As recusas de origens diferentes saem todas juntas no envio, sempre na mesma ordem.</summary>
public sealed class SubmeterInscricaoSequenciaDasRecusasTests
{
    private static readonly (string Campo, string Codigo)[] RecusasNaOrdem =
    [
        ("CAMPO_DESCONHECIDO", InscricaoErrorCodes.DadoForaDoFormulario),
        ("ENDERECO_RESIDENCIAL.logradouro", InscricaoErrorCodes.EnderecoLogradouroObrigatorio),
        ("ENDERECO_RESIDENCIAL.bairro", InscricaoErrorCodes.EnderecoBairroObrigatorio),
        ("ENDERECO_RESIDENCIAL", InscricaoErrorCodes.EnderecoCepNaoConfirmado),
        ("APELIDO", InscricaoErrorCodes.ValorForaDoTipo),
        ("CPF", InscricaoErrorCodes.CpfDiferenteDoDono),
        ("documentos", InscricaoErrorCodes.DocumentoObrigatorioAusente),
        ("ESCOLA", InscricaoErrorCodes.ItemObrigatorioAusente),
        ("INSCRICAO:TERMO_VERACIDADE", InscricaoErrorCodes.TermoNaoAceito),
        ("NATURALIDADE_MUNICIPIO", ConferenciaEnderecoGeoErrorCodes.MunicipioNaoEncontrado),
    ];

    private static readonly (string?, string, string)[] AntesDosDocumentos =
    [
        ("CAMPO_DESCONHECIDO", InscricaoErrorCodes.DadoForaDoFormulario, "Este campo não pertence ao formulário desta inscrição."),
        ("ENDERECO_RESIDENCIAL.logradouro", InscricaoErrorCodes.EnderecoLogradouroObrigatorio, "Informe o logradouro (rua, avenida ou similar) do seu endereço."),
        ("ENDERECO_RESIDENCIAL.bairro", InscricaoErrorCodes.EnderecoBairroObrigatorio, "Informe o bairro do seu endereço."),
        ("ENDERECO_RESIDENCIAL", InscricaoErrorCodes.EnderecoCepNaoConfirmado, "O CEP informado não corresponde a uma rua cadastrada nos Correios. Confira o número; se o seu endereço usa o CEP geral da cidade ou do bairro, confirme no formulário."),
        ("APELIDO", InscricaoErrorCodes.ValorForaDoTipo, "A resposta não tem o tipo que o campo pede."),
        ("CPF", InscricaoErrorCodes.CpfDiferenteDoDono, "O CPF informado tem de ser o do titular da conta."),
    ];

    private static readonly (string?, string, string)[] DepoisDosDocumentos =
    [
        ("ESCOLA", InscricaoErrorCodes.ItemObrigatorioAusente, "O item 'ESCOLA' é obrigatório e está sem resposta."),
        ("INSCRICAO:TERMO_VERACIDADE", InscricaoErrorCodes.TermoNaoAceito, "O termo «Termo de veracidade» é obrigatório e não foi aceito."),
        ("NATURALIDADE_MUNICIPIO", ConferenciaEnderecoGeoErrorCodes.MunicipioNaoEncontrado, "Município inexistente (dublê de teste)."),
    ];

    [Fact(DisplayName = "Endereço, valores, documento, itens obrigatórios, termo e município recusados saem juntos, nesta ordem")]
    public async Task Handle_RecusasDeVariasOrigens_SaemJuntasNaOrdem()
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo(
            outrosItens: [ItemEscolaObrigatorio()], exigencias: ExigenciaDeLaudo));

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(
            PedidoComVariosProblemas(cenario), geo: GeoQueConhece().ComCep("99999000", Belem, "PA", "faixa-cidade"));

        // O campo do documento leva o identificador da exigência, que muda a cada execução.
        resultado.Errors.Select(static e => (e.Field!.Split('.')[0] == "documentos" ? "documentos" : e.Field!, e.Error.Code))
            .Should().Equal(RecusasNaOrdem);
    }

    [Fact(DisplayName = "A falta da residência e a de cada pessoa da família saem juntas das demais recusas, nesta ordem")]
    public async Task Handle_FaltasDaFamilia_SaemJuntasDasDemaisNaOrdem()
    {
        (CenarioDoEnvioDeTeste cenario, EditalComDocumentoPorPessoaDeTeste edital) = NaInscricao(ItemEscolaObrigatorio());

        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(
            PedidoComVariosProblemas(cenario) with { Grupos = Pessoas() }, geo: GeoQueConhece().ComCep("99999000", Belem, "PA", "faixa-cidade"));

        Sequencia(resultado.Errors).Should().Equal(
        [
            .. AntesDosDocumentos,
            edital.FaltaDaResidencia,
            edital.FaltaDe(Marina),
            edital.FaltaDe(Otavio),
            .. DepoisDosDocumentos,
        ]);
    }

    private static InscricaoRequest PedidoComVariosProblemas(CenarioDoEnvioDeTeste cenario)
    {
        Dictionary<string, JsonElement> respostas = RespostasDoConjuntoBasico(PersonasDeTeste.KevinCarvalho);
        respostas["APELIDO"] = JsonSerializer.SerializeToElement(new[] { "Nanda" });
        respostas["CAMPO_DESCONHECIDO"] = JsonSerializer.SerializeToElement("x");
        respostas["NATURALIDADE_MUNICIPIO"] = JsonSerializer.SerializeToElement("1599999");
        respostas["ENDERECO_RESIDENCIAL"] = JsonSerializer.SerializeToElement(new { cep = "99999-000", cidade = new { codigoIbge = Belem, uf = "PA" } });
        return new(OfertaDo(cenario.Configuracao), respostas, null, []);
    }

    private static DadoColetado ItemEscolaObrigatorio() => DadoColetadoDeTeste.Coletando("ESCOLA", 1)
        .ComRotulo("Escola")
        .DeTexto("LIVRE")
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComRestricoes()
        .Construir();

    private static (IReadOnlyList<DocumentoExigido>, IReadOnlyList<RegraDeComprovacao>) ExigenciaDeLaudo(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.First(static f => f.ColetaInscricao).Id;
        DocumentoExigido documento = DocumentoExigidoDeTeste.Novo().NaFase(fase).ComTipo("LAUDO", "Laudo", "CAT")
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao).Criar().Value!;
        return ([documento], [RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]);
    }
}
