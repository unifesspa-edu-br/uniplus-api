namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O que o formulário lido entrega à declaração e o que deixa de fora. O formulário recusado não entrega nada, nem as partes que a
/// leitura adotou nele; o grupo recusado não entrega os campos; a opção só vale com o item que a declara.
/// </summary>
internal static class PartesDeclaradasDoFormulario
{
    internal static IEnumerable<DadoColetado> Itens(this FormularioLido formulario) =>
        formulario.Recusado ? [] : formulario.Itens.Select(static item => item.Item).OfType<DadoColetado>();

    /// <summary>Todo campo que o formulário coleta: os itens e os campos dos grupos, que se distinguem pelo grupo.</summary>
    internal static IEnumerable<DadoColetado> Campos(this FormularioLido formulario) =>
        [.. formulario.Itens(), .. formulario.Grupos().SelectMany(static grupo => grupo.Subitens)];

    internal static IEnumerable<GrupoColetado> Grupos(this FormularioLido formulario) =>
        formulario.Recusado ? [] : formulario.Grupos.Select(static grupo => grupo.Grupo).OfType<GrupoColetado>();

    internal static IEnumerable<TermoExigidoFormulario> Termos(this FormularioLido formulario) =>
        formulario.Recusado ? [] : formulario.Termos.Select(static termo => termo.Termo).OfType<TermoExigidoFormulario>();

    internal static IEnumerable<OpcaoDoDado> Opcoes(this FormularioLido formulario)
    {
        if (formulario.Recusado)
        {
            return [];
        }

        IEnumerable<ItemLido> dosGrupos = formulario.Grupos.Where(static grupo => grupo.Grupo is not null).SelectMany(static grupo => grupo.Campos);

        return formulario.Itens.Concat(dosGrupos).Where(static item => item.Item is not null).SelectMany(static item => item.Opcoes.Adotadas);
    }

    /// <summary>Os códigos do que o formulário não entrega, para quem cita um deles não ganhar causa nova: a causa é a da parte recusada.</summary>
    internal static IEnumerable<string> CodigosNaoDeclarados(this FormularioLido formulario)
    {
        IEnumerable<string?> dosCampos = formulario.Grupos.SelectMany(grupo =>
            grupo.Campos.Where(campo => formulario.Recusado || grupo.Grupo is null || campo.Recusado).Select(static campo => campo.CodigoDoDado));
        IEnumerable<string?> codigos =
        [
            .. formulario.Recusado ? new[] { formulario.Codigo } : Array.Empty<string?>(),
            .. formulario.Itens.Where(item => formulario.Recusado || item.Recusado).Select(static item => item.CodigoDoDado),
            .. dosCampos,
            .. formulario.CodigosDosGruposNaoDeclarados(),
            .. formulario.Termos.Where(termo => formulario.Recusado || termo.Termo is null).Select(static termo => termo.Codigo),
        ];

        return codigos.Where(static codigo => !string.IsNullOrWhiteSpace(codigo)).Select(static codigo => codigo!);
    }

    /// <summary>Os códigos dos grupos que o formulário não entrega: o formulário recusado inteiro, ou o grupo que a leitura não adotou.</summary>
    internal static IEnumerable<string> CodigosDosGruposNaoDeclarados(this FormularioLido formulario) =>
        formulario.Grupos.Where(grupo => formulario.Recusado || grupo.Grupo is null)
            .Select(static grupo => grupo.Codigo?.Trim()).OfType<string>().Where(static codigo => codigo.Length > 0);

    /// <summary>Os códigos dos formulários que a leitura não adotou, como o documento os enviou: a causa é a do formulário ou a da sua fase.</summary>
    internal static IEnumerable<string> CodigosDosFormulariosNaoDeclarados(this IEnumerable<FormularioLido> formularios) =>
        formularios.Where(static formulario => formulario.Recusado && !string.IsNullOrWhiteSpace(formulario.Codigo))
            .Select(static formulario => formulario.Codigo!);
}
