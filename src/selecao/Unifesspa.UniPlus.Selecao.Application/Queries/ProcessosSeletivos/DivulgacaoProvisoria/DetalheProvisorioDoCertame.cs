namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.DivulgacaoProvisoria;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.DivulgacaoProvisoria;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal static class DetalheProvisorioDoCertame
{
    internal static CertamePublicadoDto De(ProcessoDivulgadoProvisoriamente processo, IEnderecoNoAcervoPublico acervo)
    {
        Uri endereco = acervo.De(processo.ChaveDoEditalNoAcervo);
        return new CertamePublicadoDto(
            processo.ProcessoSeletivoId, processo.IdentificadorLegivel, processo.AtoDoEditalId, processo.Nome,
            ProjecaoDoCertamePublicado.Versao, $"provisorio-{processo.IdentificadorLegivel}",
            new TipoCatalogadoCertameDto(processo.TipoProcessoCodigo, processo.TipoProcessoNome),
            Periodo(processo), Localidade(), UnidadeAdministradora(), DocumentoEdital(processo, endereco),
            [], new OpcoesDeCursoCertameDto(processo.OpcoesDeCurso), processo.ModalidadesOfertadas, [], [],
            CodigoComRotulo<OrigemCandidatos>.De(OrigemCandidatos.InscricaoPropria), [], [],
            new AtendimentoCertameDto([], [], []), null, null)
        {
            Situacao = CodigoComRotulo<SituacaoDoCertame>.De(SituacaoDoCertame.EmBreve),
            EditaisPublicados = [EditalPublicado(processo, endereco)],
        };
    }

    private static PeriodoInscricaoCertameDto Periodo(ProcessoDivulgadoProvisoriamente processo) =>
        new(processo.NumeroDoEdital, processo.InscricoesDe, processo.InscricoesAte);

    private static LocalidadeCertameDto Localidade() => new("1504208", "Marabá", "PA", FusoHorarioDto.Institucional);

    private static UnidadeAdministradoraCertameDto UnidadeAdministradora() =>
        new("CEPS", "Centro de Processos Seletivos", "CENTRO", "Marabá", "PA");

    private static DocumentoEditalCertameDto DocumentoEdital(ProcessoDivulgadoProvisoriamente processo, Uri endereco) =>
        new(processo.DocumentoDoEditalId, processo.ResumoSha256DoEdital, endereco);

    private static EditalPublicadoCertameDto EditalPublicado(ProcessoDivulgadoProvisoriamente processo, Uri endereco) =>
        new(processo.AtoDoEditalId, endereco,
        [
            new DocumentoDoAtoCertameDto("principal", processo.NomeDoArquivoDoEdital, "application/pdf",
                processo.TamanhoDoEditalEmBytes, processo.ResumoSha256DoEdital, endereco),
        ]);
}
