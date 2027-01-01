namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os documentos a decidir de um cadastro fictício em que tudo o que a etapa exige foi enviado.</summary>
internal static class ItensDaAnaliseDeTeste
{
    internal static ItensDaAnalise ComUmDocumento(Guid etapaId, Guid avaliacaoId) =>
        Todos(etapaId, avaliacaoId, ExigenciaDaEtapaDeTeste.Exigir(etapaId, ClassificacaoDeProtecao.Pessoal));

    internal static ItensDaAnalise SemDocumento() => Todos(Guid.CreateVersion7(), Guid.CreateVersion7());

    private static ItensDaAnalise Todos(Guid etapaId, Guid avaliacaoId, params RegraDeComprovacao[] regras)
    {
        IEnumerable<DocumentoExigido> documentos = regras.Select(static regra => regra.DocumentoExigido!);
        return ItensDaAnalise.DaEtapa(etapaId, avaliacaoId, [.. documentos.Select(static documento => new ExigenciaDoCadastro(documento.Id,
            OcorrenciaId: null, documento.ExigidoNaEtapaId, documento.Obrigatorio, Dispensada: false, TemArquivo: true))], ComTudoEnviado(regras));
    }

    /// <summary>As regras informadas com o documento de cada uma enviado; sem regra, a comprovação de quem não tem o que comprovar.</summary>
    internal static ComprovacaoDoCadastro ComTudoEnviado(params RegraDeComprovacao[] regras) => ComprovacaoDoCadastro.De(
        RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(regras),
        new AvaliacaoFormulario(new Dictionary<string, DadoResolvido>(StringComparer.Ordinal), [], [], [], []),
        regras.ToDictionary(static regra => regra.DocumentoExigido!.Id,
            static _ => (IReadOnlyList<ApresentacaoDocumento>)[new ApresentacaoDocumento(Guid.CreateVersion7())]), ExigenciasQueAguardamDados.Nenhuma).Value!;
}
