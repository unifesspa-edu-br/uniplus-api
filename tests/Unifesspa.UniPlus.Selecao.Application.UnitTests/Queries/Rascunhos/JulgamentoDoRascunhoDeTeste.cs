namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// Julga o documento de um rascunho como o painel e a conferência da primeira publicação o julgam, cada um sobre o seu processo montado
/// do mesmo documento: o painel recopia o conjunto básico no processo que avalia, e a conferência não pode partir desse processo.
/// </summary>
internal sealed class JulgamentoDoRascunhoDeTeste
{
    public const string CodigoDaCobertura = "exigencia_sem_regra_de_documento";
    public const string SufixoNaoConferido = "(não conferido por inteiro: a leitura recusou documento exigido, regra de documento ou a fase ou etapa citada por um documento exigido; corrija o que foi recusado para que este item possa ser conferido)";
    public const string Exigencia = """{ "chave": "comprovante", "tipoDocumentoCodigo": "COMPROVANTE", "faseChave": "inscricao", "formularioCodigo": "INSCRICAO", "aplicabilidade": "GERAL", "formatosPermitidos": { "qualquer": true }, "obrigatorio": true }""";
    public const string RegraDoComprovante = """{ "forma": "DOCUMENTO", "exigenciaChave": "comprovante" }""";
    private const string BaseLegalResolvida = "\"basesLegais\": [{ \"referencia\": \"Edital\", \"abrangencia\": \"INTERNA_EDITAL\", \"situacao\": \"RESOLVIDO\" }]";

    public static string SegundoDocumentoInexistente => Exigencia.Replace("\"comprovante\"", "\"segundo\"", StringComparison.Ordinal)
        .Replace("\"COMPROVANTE\"", "\"INEXISTENTE\"", StringComparison.Ordinal);
    public static string ExigenciaComBaseLegal => Exigencia.Replace("\"obrigatorio\": true", $"\"obrigatorio\": true, {BaseLegalResolvida}", StringComparison.Ordinal);

    public static readonly InstanteDoComando Instante = new(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero), new DateOnly(2026, 11, 28));

    public static string DocumentoCom(string identificacao, string outrosBlocos = "") => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { {{identificacao}} }, {{outrosBlocos}} {{CenarioDoRascunho.SemProvaPresencial}} }
        """;

    public static string Identificacao(bool comLocalidade = false) =>
        """ "nome": "Processo fictício", "unidadeAdministradoraCodigo": "CEPS", "tipoProcessoCodigo": "SISU", "origemCandidatos": "IMPORTACAO_EXTERNA", "identificadorLegivel": "processo-ficticio-2027" """
        + (comLocalidade ? """, "localidadeCodigoIbge": "1505304" """ : string.Empty);

    public static string[] Pendentes(ConformidadeProcessoSeletivoDto painel) =>
        [.. painel.Itens.Where(static item => !item.Ok).Select(static item => item.Codigo)];

    public static string Blocos(bool obrigatorio, string regra) => $$"""
        "cronograma": { "fases": [{ "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" }] },
        "formularios": [{ "codigo": "INSCRICAO", "obrigatorio": true, "faseChave": "inscricao", "titulo": "Inscrição", "inicioDoEnvio": "2027-03-01T00:00:00Z", "fimDoEnvio": "2027-03-10T00:00:00Z", "consequenciaDaFaltaDeEnvio": "ELIMINA_DO_PROCESSO", "paginas": [{ "codigo": "DADOS", "ordem": 0, "tipo": "SECAO", "titulo": "Dados" }, { "codigo": "REVISAO", "ordem": 1, "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisão" }], "itens": [] }],
        "documentosExigidos": { "exigencias": [{{Exigencia.Replace("\"obrigatorio\": true", $"\"obrigatorio\": {obrigatorio.ToString().ToLowerInvariant()}", StringComparison.Ordinal)}}], "regrasDeComprovacao": [ {{regra}} ] },
        """;

    public static string ComDuasExigencias(string blocos)
    {
        string segundo = Exigencia.Replace("\"comprovante\"", "\"segundo\"", StringComparison.Ordinal);
        return blocos.Replace(Exigencia, $"{Exigencia}, {segundo}", StringComparison.Ordinal);
    }

    public CenarioDoRascunho Cenario { get; } = new();

    public bool CatalogoConfigurado { get; set; }

    public void ConfigurarTipoDeDocumento()
    {
        TipoDocumentoView tipo = new(Guid.CreateVersion7(), "COMPROVANTE", "Comprovante fictício", "PESSOAL", new(ClassificacaoDeProtecao.Pessoal, "Comprovação documental", "CUMPRIMENTO_OBRIGACAO_LEGAL", true), new([new("PDF", "PDF")], 10_485_760));
        Cenario.TiposDeDocumento.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns([tipo]);
    }

    // O painel recopia o conjunto básico no processo que avalia: a conferência da publicação parte de outro processo montado do mesmo documento.
    public async Task<ResultadoDoJulgamento> JulgarAsync(
        ProcessoSeletivo processoDoPainel, PrimeiraPublicacaoDoRascunho origemDoPainel, ProcessoSeletivo processo, PrimeiraPublicacaoDoRascunho origem)
    {
        ServicosDoCongelamentoDeTeste doPainel = ServicosDoCongelamentoDeTeste.Para(processoDoPainel);
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        if (CatalogoConfigurado)
        {
            doPainel.ComCatalogoDeDados(Cenario.DadosDoCandidato);
            servicos.ComCatalogoDeDados(Cenario.DadosDoCandidato);
        }

        ConformidadeProcessoSeletivoDto painel = await doPainel.Avaliacao().AvaliarAntesDaPrimeiraPublicacaoAsync(processoDoPainel, origemDoPainel, CancellationToken.None);
        EditalDeclarado edital = new(null, null, null, Guid.CreateVersion7(), null);
        Result<AtoEDocumentoConferidos> ato = await servicos.AtoEDocumento().ConferirAsync(processo.Id, edital, NovoAto(), origem, CancellationToken.None);
        ato.IsSuccess.Should().BeTrue(ato.Error?.Message);

        return new(painel, await servicos.Conferencia().ConferirAsync(processo, edital, ato.Value!, origem, CancellationToken.None), origem, processoDoPainel);
    }

    private async Task<ConfiguracaoDoRascunho> MontarAsync(RascunhoDeProcessoSeletivo rascunho)
    {
        Result<ConfiguracaoDoRascunho> montada = await new ConfiguracaoDoRascunhoAPublicar(Cenario.Leitura, Cenario.UnidadesDoDocumento)
            .MontarAsync(rascunho, Instante, CancellationToken.None);
        montada.IsSuccess.Should().BeTrue(montada.Error?.Message);

        return montada.Value!;
    }

    public async Task<ResultadoDoJulgamento> JulgarORascunhoAsync(RascunhoDeProcessoSeletivo rascunho)
    {
        ConfiguracaoDoRascunho doPainel = await MontarAsync(rascunho);
        ConfiguracaoDoRascunho daConferencia = await MontarAsync(rascunho);

        return await JulgarAsync(doPainel.Processo, doPainel.Origem, daConferencia.Processo, daConferencia.Origem);
    }

    public async Task<ResultadoDoJulgamento> JulgarODocumentoAsync(string documento)
    {
        Cenario.Tipos.ObterAtivoPorCodigoAsync("SISU", Arg.Any<CancellationToken>()).Returns(new TipoProcessoView(Guid.CreateVersion7(), "SISU", "Sistema de Seleção Unificada", null));
        Cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);

        return await JulgarORascunhoAsync(Cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento));
    }

}

internal sealed record ResultadoDoJulgamento(ConformidadeProcessoSeletivoDto Painel, Result<ConfiguracaoConferida> Conferencia, PrimeiraPublicacaoDoRascunho Origem, ProcessoSeletivo ProcessoDoPainel);
