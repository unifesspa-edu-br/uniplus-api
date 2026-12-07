namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Certame divulgado e a sua projeção prontos para os testes de leitura pública.
/// </summary>
internal static class CertameDivulgadoDeTeste
{
    internal static readonly DateTimeOffset Agora = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    internal static CertameDivulgado DaVersao(VersaoConfiguracao versao)
    {
        CertameDivulgado divulgado = CertameDivulgado.Criar(
            versao.ProcessoSeletivoId, new(versao.NumeroVersao, versao.AtoCriadorId, versao.HashConfiguracao, "1", "{}", versao.VigenteAPartirDe),
            new FacetasDoCertameDivulgado("processo-teste", "Processo de teste", "001/2026", [], Agora, Agora.AddDays(30)));
        divulgado.AbrirEntradaDoAto(Ato(versao.AtoCriadorId, versao.NumeroVersao));
        return divulgado;
    }

    internal static AtoADivulgar Ato(Guid atoId, int? numeroVersao) => new(atoId, numeroVersao, "Ato", null, null, null, new DateOnly(2026, 12, 10));

    /// <summary>Registra a entrada do ato como a divulgação a grava: pendente, e com endereço se a cópia já ocorreu.</summary>
    internal static void Registrar(CertameDivulgado divulgado, AtoDivulgado edital)
    {
        ArgumentNullException.ThrowIfNull(divulgado);
        ArgumentNullException.ThrowIfNull(edital);

        divulgado.AbrirEntradaDoAto(Ato(edital.AtoId, edital.NumeroVersao));
        if (edital.UrlDownload is not null)
        {
            divulgado.RegistrarEnderecos(edital.AtoId, edital.UrlDownload, edital.Documentos ?? []);
        }
    }

    internal static CertameDivulgado Divulgado(
        Guid processoId,
        CertamePublicadoDto projecao,
        DateTimeOffset? inscricoesDe = null,
        DateTimeOffset? inscricoesAte = null) =>
        CertameDivulgado.Criar(processoId, new(1, projecao.AtoCriadorId, new string('a', 64), ProjecaoDoCertamePublicado.Versao, JsonSerializer.Serialize(projecao, ProjecaoDoCertamePublicado.OpcoesDoDocumento), Agora), new FacetasDoCertameDivulgado(
                projecao.IdentificadorLegivel,
                projecao.Nome,
                projecao.Periodo.Numero,
                projecao.ModalidadesOfertadas,
                inscricoesDe ?? Agora.AddDays(-1),
                inscricoesAte ?? Agora.AddDays(20)));

    internal static CertamePublicadoDto Projecao(Guid processoId) => new(
        processoId, IdentificadoresDeTeste.Novo().Valor, Guid.CreateVersion7(), "SISU 2026.1", ProjecaoDoCertamePublicado.Versao, new string('a', 64),
        new TipoCatalogadoCertameDto("SISU", "Sistema de Seleção Unificada"),
        new PeriodoInscricaoCertameDto("001/2026", Agora.AddDays(-1), Agora.AddDays(20)),
        new LocalidadeCertameDto("1504208", "Marabá", "PA", FusoHorarioDto.Institucional),
        new UnidadeAdministradoraCertameDto("UNIFESSPA", "Universidade", "Autarquia", "Marabá", "PA"),
        new DocumentoEditalCertameDto(Guid.CreateVersion7(), new string('b', 64), new Uri("https://acervo.teste/edital.pdf")),
        [], new OpcoesDeCursoCertameDto(1), ["AC"], [new QuadroDeVagasCertameDto(Guid.CreateVersion7(), [], 100)],
        [], CodigoComRotulo<OrigemCandidatos>.De(OrigemCandidatos.ImportacaoExterna), [], [], new AtendimentoCertameDto([], [], []), null, null);
}
