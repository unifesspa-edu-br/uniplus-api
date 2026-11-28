namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// A conformidade legal do rascunho usa a consulta do processo gravado: o tipo de processo e a origem dos candidatos chegam como valores,
/// e a identificação incompleta só recusa o que a consulta precisa dela.
/// </summary>
public sealed class ObterConformidadeLegalDoRascunhoQueryHandlerTests
{
    private const string TipoCitado = "SISU";
    private static readonly DateOnly DataDeReferencia = new(2026, 3, 1);

    private readonly CenarioDoPainelDoRascunho _cenario = new();

    private static string DocumentoCom(string identificacao) => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { {{identificacao}} }, {{CenarioDoRascunho.SemProvaPresencial}} }
        """;

    private static string Tipo(string codigo = TipoCitado) => $$""" "tipoProcessoCodigo": "{{codigo}}" """;

    private static string Origem(string codigo) => $$""" "origemCandidatos": "{{codigo}}" """;

    private static string Unidade() => """ "unidadeAdministradoraCodigo": "CEPS" """;

    private static string Nome() => """ "nome": "Processo fictício" """;

    private static string Identificador() => """ "identificadorLegivel": "processo-ficticio-2027" """;

    private static string Juntar(params string[] campos) => string.Join(", ", campos);

    private static string[] Codigos(Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado) =>
        [.. resultado.Errors.Select(static causa => causa.Error.Code)];

    private void OTipoExisteNoCadastro() =>
        _cenario.Rascunho.Tipos.ObterAtivoPorCodigoAsync(TipoCitado, Arg.Any<CancellationToken>())
            .Returns(new TipoProcessoView(Guid.CreateVersion7(), TipoCitado, "Sistema de Seleção Unificada", null));

    private Task<Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>>> ConsultarAsync(
        string documento, DateOnly? dataReferencia = null)
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento);

        return _cenario.ConformidadeLegalAsync(rascunho.Id, dataReferencia, CenarioDaConsultaDeConformidadeLegal.SemNenhumProcesso());
    }

    [Fact(DisplayName = "Sem tipo de processo no documento, a consulta recusa com o tipo ausente, apontando o campo do documento")]
    public async Task SemTipo_RecusaComTipoAusente()
    {
        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await ConsultarAsync(DocumentoCom(Juntar(Nome(), Unidade())), DataDeReferencia);

        resultado.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(causa =>
            causa.Error.Code == ProcessoSeletivoErrorCodes.TipoProcessoAusente && causa.Field == "/identificacao/tipoProcessoCodigo");
    }

    [Fact(DisplayName = "O tipo citado que o cadastro não tem recusa só com a causa da leitura, sem a do tipo ausente")]
    public async Task TipoCitadoInexistente_RecusaSoComACausaDaLeitura()
    {
        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await ConsultarAsync(
            DocumentoCom(Juntar(Nome(), Unidade(), Tipo("TIPO_QUE_NAO_EXISTE"))), DataDeReferencia);

        Codigos(resultado).Should().Equal(ProcessoSeletivoErrorCodes.TipoProcessoNaoEncontradoOuInativo);
    }

    [Fact(DisplayName = "Sem tipo e com inscrição própria sem fase que a colete, as duas recusas se somam, a do tipo primeiro")]
    public async Task SemTipoEInscricaoPropriaSemFase_SomaAsDuasRecusas()
    {
        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await ConsultarAsync(
            DocumentoCom(Juntar(Nome(), Unidade(), Origem("INSCRICAO_PROPRIA"))));

        Codigos(resultado).Should().Equal(ProcessoSeletivoErrorCodes.TipoProcessoAusente, "ProcessoSeletivo.InscricaoPropriaSemFaseDeColeta");
    }

    [Fact(DisplayName = "Sem origem dos candidatos e sem fase que colete inscrição, a recusa é a da origem ausente")]
    public async Task SemOrigemESemFaseDeColeta_RecusaComOrigemAusente()
    {
        OTipoExisteNoCadastro();

        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await ConsultarAsync(DocumentoCom(Juntar(Nome(), Unidade(), Tipo())));

        resultado.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(causa =>
            causa.Error.Code == ProcessoSeletivoErrorCodes.OrigemCandidatosAusente && causa.Field == "/identificacao/origemCandidatos");
    }

    [Fact(DisplayName = "Sem tipo e sem origem, a recusa do tipo vem antes da da origem")]
    public async Task SemTipoESemOrigem_RecusaOTipoAntesDaOrigem()
    {
        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await ConsultarAsync(DocumentoCom(Juntar(Nome(), Unidade())));

        Codigos(resultado).Should().Equal(ProcessoSeletivoErrorCodes.TipoProcessoAusente, ProcessoSeletivoErrorCodes.OrigemCandidatosAusente);
    }

    [Fact(DisplayName = "Com o tipo declarado, a identificação sem nome, sem unidade e sem origem não impede a consulta")]
    public async Task IdentificacaoIncompletaComTipo_Responde()
    {
        OTipoExisteNoCadastro();

        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await ConsultarAsync(DocumentoCom(Tipo()), DataDeReferencia);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Corpo.DataReferencia.Should().Be(DataDeReferencia);
    }

    [Fact(DisplayName = "A consulta traz o id do rascunho como id do processo e a revisão do rascunho lido")]
    public async Task Consulta_TrazOIdEARevisaoDoRascunho()
    {
        OTipoExisteNoCadastro();
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, DocumentoCom(Tipo()));

        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await _cenario.ConformidadeLegalAsync(
            rascunho.Id, DataDeReferencia, CenarioDaConsultaDeConformidadeLegal.SemNenhumProcesso());

        resultado.Value!.Corpo.ProcessoSeletivoId.Should().Be(rascunho.Id);
        resultado.Value.Revisao.Should().Be(rascunho.ETag);
    }

    [Fact(DisplayName = "Sem permissão de configurar na unidade do rascunho, a recusa é a do processo não encontrado, antes de ler o documento")]
    public async Task SemPermissao_RecusaComoNaoEncontradoAntesDeLerODocumento()
    {
        _cenario.Rascunho.NaoPodeConfigurarEm(CenarioDoRascunho.Ceps);

        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> resultado = await ConsultarAsync(DocumentoCom(Tipo()), DataDeReferencia);

        Codigos(resultado).Should().Equal("ProcessoSeletivo.NaoEncontrado");
        await _cenario.Rascunho.Unidades.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }

    [Fact(DisplayName = "O mesmo documento, gravado como processo, dá o mesmo resultado nas duas rotas")]
    public async Task MesmoDocumentoGravado_DaOMesmoResultadoNasDuasRotas()
    {
        OTipoExisteNoCadastro();
        string documento = DocumentoCom(Juntar(Nome(), Unidade(), Tipo(), Origem("IMPORTACAO_EXTERNA"), Identificador()));
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento);
        CenarioDaConsultaDeConformidadeLegal consulta = CenarioDaConsultaDeConformidadeLegal.SemNenhumProcesso();
        ProcessoSeletivo gravado = (await _cenario.Montagem.MontarAsync(rascunho, new(DateTimeOffset.UnixEpoch, DateOnly.FromDateTime(DateTime.UnixEpoch)), CancellationToken.None)).Value!.Processo;
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(gravado.Id, Arg.Any<CancellationToken>()).Returns(gravado);

        Result<ConformidadeLegalProcessoSeletivoDto> doGravado = await ObterConformidadeLegalProcessoSeletivoQueryHandler.Handle(
            new ObterConformidadeLegalProcessoSeletivoQuery(gravado.Id, DataDeReferencia), repositorio, consulta.Consulta(), CancellationToken.None);
        Result<RespostaComRevisaoDoRascunho<ConformidadeLegalProcessoSeletivoDto>> doRascunho = await _cenario.ConformidadeLegalAsync(
            rascunho.Id, DataDeReferencia, consulta);

        doRascunho.Value!.Corpo.Should().BeEquivalentTo(doGravado.Value);
    }
}
