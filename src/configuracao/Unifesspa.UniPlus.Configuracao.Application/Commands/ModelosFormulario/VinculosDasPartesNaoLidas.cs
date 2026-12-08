namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que as partes que a leitura recusou vinculam no catálogo, para que o vínculo novo a dado desativado ou sem a aprovação da
/// proteção de dados saia junto das demais recusas. Entram o dado de cada campo e de cada documento recusados, como veio no
/// pedido, e as condições montadas das partes recusadas e das partes lidas em grupo recusado. Só a condição que não se montou fica de fora.
/// </summary>
internal static class VinculosDasPartesNaoLidas
{
    public static VinculosDeDados De(ConteudoLido conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return VinculosDeDados.Unir(
        [
            VinculosDeDados.De(Dados(conteudo.PartesNaoLidas), Condicoes(conteudo.PartesNaoLidas).Select(static c => (c.Dado, c.Valor))),
            .. conteudo.Grupos.CamposDeGruposNaoLidos.Select(static c => c.Campo.Vinculos()),
            .. conteudo.Documentos.DocumentosDeGruposNaoLidos.Select(static d => d.Documento.Vinculos()),
        ]);
    }
    private static IEnumerable<string> Dados(PartesNaoLidas partes) =>
        partes.Campos.Select(static c => c.DadoCodigo).OfType<string>()
            .Concat(partes.Campos.SelectMany(static c => c.Regras.Restricoes.OfType<RestricaoValor>().SelectMany(static r => r.DadosCitados)))
            .Concat(partes.Documentos.Select(static d => d.DadoPorOpcao).OfType<string>().Where(CodigoDadoCandidato.EhValido));

    private static IEnumerable<CondicaoDnf> Condicoes(PartesNaoLidas partes) =>
        partes.Campos.SelectMany(static c => c.Regras.CondicoesDoCampo(c.DadoCodigo))
            .Concat(partes.Paginas.Concat(partes.Grupos).SelectMany(static p => p.Predicados)
                .Concat(partes.Termos.SelectMany(static t => t.Predicados))
                .Concat(partes.Documentos.SelectMany(static d => d.Predicados))
                .SelectMany(static p => p.Predicado?.Clausulas ?? [])
                .SelectMany(static c => c.Condicoes));
}
