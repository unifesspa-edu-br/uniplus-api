namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que as partes que a leitura recusou vinculam no catálogo, para que o vínculo novo a dado desativado ou sem a aprovação da
/// proteção de dados saia junto das demais recusas. Entram o dado de cada campo e de cada documento recusados, como veio no
/// pedido, e tudo o que os campos e os documentos que a leitura aceitou em grupo recusado citam. O que uma regra recusada cita
/// fica de fora: depende do que foi recusado.
/// </summary>
internal static class VinculosDasPartesNaoLidas
{
    public static VinculosDeDados De(ConteudoLido conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return VinculosDeDados.Unir(
        [
            VinculosDeDados.De(
                conteudo.PartesNaoLidas.Campos.Select(static c => c.DadoCodigo).OfType<string>().Concat(conteudo.PartesNaoLidas.DadosPorOpcaoDeDocumentos), []),
            .. conteudo.Grupos.CamposDeGruposNaoLidos.Select(static c => c.Campo.Vinculos()),
            .. conteudo.Documentos.DocumentosDeGruposNaoLidos.Select(static d => d.Documento.Vinculos()),
        ]);
    }
}
