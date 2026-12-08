namespace Unifesspa.UniPlus.Selecao.Application.Commands.ObrigatoriedadesLegais;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as referências aceitas do predicado nos cadastros.</summary>
public sealed class ReferenciasDoPredicado(
    ITipoEtapaReader tipoEtapaReader,
    IModalidadeReader modalidadeReader,
    ITipoDocumentoReader tipoDocumentoReader,
    ITipoDeficienciaReader tipoDeficienciaReader,
    IRegraCatalogoReader regraCatalogoReader)
{
    /// <summary>Devolve uma recusa por referência inexistente.</summary>
    public Task<IReadOnlyList<FieldError>> ConferirAsync(PredicadoObrigatoriedade? predicado, CancellationToken cancellationToken) => predicado switch
    {
        EtapaObrigatoria e => ConferirEtapaAsync(e, cancellationToken),
        DocumentoObrigatorioParaModalidade d => ConferirDocumentoAsync(d, cancellationToken),
        ModalidadesMinimas m => ConferirModalidadesAsync(m, cancellationToken),
        AtendimentoDisponivel a => ConferirNecessidadesAsync(a, cancellationToken),
        DesempateDeveIncluir d => ConferirCriterioAsync(d, cancellationToken),
        _ => Task.FromResult<IReadOnlyList<FieldError>>([]),
    };

    internal static DomainError TipoEtapaNaoEncontradoOuInativo() => new("ObrigatoriedadeLegal.TipoEtapaNaoEncontradoOuInativo", "Tipo de etapa não encontrado ou não está ativo.");
    internal static DomainError ModalidadeNaoEncontrada() => new("ObrigatoriedadeLegal.ModalidadeNaoEncontrada", "A modalidade não existe no cadastro ou foi removida.");
    internal static DomainError TipoDocumentoNaoEncontrado() => new("ObrigatoriedadeLegal.TipoDocumentoNaoEncontrado", "O tipo de documento não existe no cadastro ou foi removido.");
    internal static DomainError TipoDeficienciaNaoEncontrada() => new("ObrigatoriedadeLegal.TipoDeficienciaNaoEncontrada", "O tipo de deficiência não existe no cadastro ou foi removido.");
    internal static DomainError CriterioDesempateNaoEncontrado() => new("ObrigatoriedadeLegal.CriterioDesempateNaoEncontrado", "Critério de desempate não encontrado no catálogo de regras.");

    private async Task<IReadOnlyList<FieldError>> ConferirEtapaAsync(EtapaObrigatoria etapa, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(etapa.TipoEtapaCodigo)) return [];
        return await tipoEtapaReader.ObterAtivoPorCodigoAsync(etapa.TipoEtapaCodigo, ct).ConfigureAwait(false) is null
            ? [new FieldError(ObrigatoriedadeLegal.CampoDoPredicado("tipoEtapaCodigo"), TipoEtapaNaoEncontradoOuInativo())] : [];
    }

    private async Task<IReadOnlyList<FieldError>> ConferirDocumentoAsync(DocumentoObrigatorioParaModalidade documento, CancellationToken ct)
    {
        List<FieldError> erros = [];
        if (!string.IsNullOrWhiteSpace(documento.Modalidade) && !await ModalidadeVivaAsync(documento.Modalidade, ct).ConfigureAwait(false))
            erros.Add(new FieldError(ObrigatoriedadeLegal.CampoDoPredicado("modalidade"), ModalidadeNaoEncontrada()));
        if (!string.IsNullOrWhiteSpace(documento.TipoDocumento) && await tipoDocumentoReader.ObterVivoPorCodigoAsync(documento.TipoDocumento, ct).ConfigureAwait(false) is null)
            erros.Add(new FieldError(ObrigatoriedadeLegal.CampoDoPredicado("tipoDocumento"), TipoDocumentoNaoEncontrado()));
        return erros;
    }

    private async Task<IReadOnlyList<FieldError>> ConferirModalidadesAsync(ModalidadesMinimas modalidades, CancellationToken ct)
    {
        List<FieldError> erros = [];
        if (modalidades.Codigos is null) return erros;
        for (int i = 0; i < modalidades.Codigos.Count; i++)
        {
            string codigo = modalidades.Codigos[i];
            if (!string.IsNullOrWhiteSpace(codigo) && !await ModalidadeVivaAsync(codigo, ct).ConfigureAwait(false))
                erros.Add(new FieldError(ObrigatoriedadeLegal.CampoDoPredicado("codigos", i), ModalidadeNaoEncontrada()));
        }
        return erros;
    }

    private async Task<IReadOnlyList<FieldError>> ConferirNecessidadesAsync(AtendimentoDisponivel atendimento, CancellationToken ct)
    {
        List<FieldError> erros = [];
        if (atendimento.Necessidades is null || !atendimento.Necessidades.Any(c => !string.IsNullOrWhiteSpace(c))) return erros;
        IReadOnlyList<TipoDeficienciaView> vivos = await tipoDeficienciaReader.ListarVivosAsync(ct).ConfigureAwait(false);
        for (int i = 0; i < atendimento.Necessidades.Count; i++)
        {
            string codigo = atendimento.Necessidades[i];
            if (!string.IsNullOrWhiteSpace(codigo) && vivos.All(v => !string.Equals(v.Codigo, codigo, StringComparison.Ordinal)))
                erros.Add(new FieldError(ObrigatoriedadeLegal.CampoDoPredicado("necessidades", i), TipoDeficienciaNaoEncontrada()));
        }
        return erros;
    }

    private async Task<IReadOnlyList<FieldError>> ConferirCriterioAsync(DesempateDeveIncluir desempate, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(desempate.Criterio)) return [];
        IReadOnlyList<RegraCatalogo> regras = await regraCatalogoReader.ListarPorTipoAsync(TipoRegra.CriterioDesempate, ct).ConfigureAwait(false);
        return regras.Any(r => string.Equals(r.Codigo, desempate.Criterio, StringComparison.Ordinal))
            ? [] : [new FieldError(ObrigatoriedadeLegal.CampoDoPredicado("criterio"), CriterioDesempateNaoEncontrado())];
    }

    private async Task<bool> ModalidadeVivaAsync(string codigo, CancellationToken ct) =>
        await modalidadeReader.ObterVivaPorCodigoAsync(codigo, ct).ConfigureAwait(false) is not null;
}
