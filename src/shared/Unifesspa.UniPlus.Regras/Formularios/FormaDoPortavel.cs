namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;

/// <summary>
/// A forma do documento que chega de fora, conferida em um só percurso, na ordem em que o formulário portável declara os
/// campos. O arquivo importado pode trazer elemento nulo e grupo sem ocorrências, que a conversão não consegue ler sem
/// lançar exceção; por isso, havendo qualquer recusa de forma, só as de forma voltam e nada é convertido. No grupo, as
/// ocorrências são conferidas antes das regras e dos subitens.
/// </summary>
internal sealed class FormaDoPortavel
{
    private readonly List<FieldError> _recusas = [];

    private FormaDoPortavel()
    {
    }

    /// <summary>Todas as recusas de forma do documento, cada uma no caminho do elemento recusado.</summary>
    internal static IReadOnlyList<FieldError> Recusas(FormularioPortavel portavel)
    {
        FormaDoPortavel forma = new();
        forma.ListaObrigatoria(portavel.Paginas, "paginas", "Informe as páginas do formulário; envie [] quando não houver nenhuma.", forma.Pagina);
        forma.ListaObrigatoria(
            portavel.Termos, "termos", "Informe os termos do formulário; envie [] quando não houver nenhum.",
            forma.Termo);
        forma.ListaObrigatoria(
            portavel.Derivacoes, "derivacoes", "Informe as derivações do formulário; envie [] quando não houver nenhuma.", forma.Derivacao);
        forma.ListaObrigatoria(
            portavel.Agregados, "agregados", "Informe os agregados do formulário; envie [] quando não houver nenhum.", static (_, _) => { });
        return forma._recusas;
    }

    // O que o documento não pode omitir: ausente ou nulo é recusado no campo, como as demais recusas de forma.
    private void ListaObrigatoria<T>(IReadOnlyList<T>? lista, string caminho, string mensagemDeObrigatorio, Action<T, string> dentro)
        where T : class
    {
        if (Presente(lista, caminho, mensagemDeObrigatorio))
        {
            Lista(lista, caminho, dentro);
        }
    }

    private bool Presente(object? valor, string caminho, string mensagemDeObrigatorio)
    {
        if (valor is not null)
        {
            return true;
        }

        _recusas.Add(new FieldError(caminho, new DomainError(CodigosDeValidacao.Obrigatorio, mensagemDeObrigatorio)));
        return false;
    }

    private void Pagina(PaginaPortavel pagina, string caminho)
    {
        Predicado(pagina.Exibicao, $"{caminho}.exibicao");
        ListaObrigatoria(pagina.Itens, $"{caminho}.itens", "Informe os itens da página; envie [] quando não houver nenhum.", Item);
        ListaObrigatoria(pagina.Grupos, $"{caminho}.grupos", "Informe os grupos da página; envie [] quando não houver nenhum.", Grupo);
    }

    private void Grupo(GrupoPortavel grupo, string caminho)
    {
        Ocorrencias(grupo.Ocorrencias, caminho);
        if (Presente(grupo.Regras, $"{caminho}.regras", "Informe as regras do grupo."))
        {
            ExibicaoEObrigatoriedade(grupo.Regras, $"{caminho}.regras");
        }

        ListaObrigatoria(grupo.Subitens, $"{caminho}.subitens", "Informe os subitens do grupo; envie [] quando não houver nenhum.", Item);
    }

    private void Ocorrencias(OcorrenciasDoGrupoInput? ocorrencias, string caminhoDoGrupo)
    {
        if (ocorrencias is null)
        {
            _recusas.Add(new FieldError($"{caminhoDoGrupo}.{GrupoColetadoInput.CaminhoDasOcorrencias}", new DomainError(
                GrupoFormularioErrorCodes.OcorrenciasObrigatorias, "As ocorrências do grupo são obrigatórias.")));
            return;
        }

        _recusas.AddRange(OcorrenciasLidasDoGrupo.Ler(ocorrencias).Recusas.Select(recusa => recusa.NoCaminhoDoItem(caminhoDoGrupo)));
    }

    private void Termo(TermoPortavel termo, string caminho)
    {
        if (Presente(termo.Regras, $"{caminho}.regras", "Informe as regras do termo."))
        {
            ExibicaoEObrigatoriedade(termo.Regras, $"{caminho}.regras");
        }
    }

    private void Derivacao(DerivacaoPortavel derivacao, string caminho) =>
        Lista(derivacao.Regras, $"{caminho}.regras", RegraDaDerivacao);

    private void RegraDaDerivacao(RegraDerivacaoPortavel regra, string caminho)
    {
        if (Presente(regra.Quando, $"{caminho}.quando", "Informe quando a regra da derivação ativa; envie [] para a regra sempre ativa."))
        {
            Predicado(regra.Quando, $"{caminho}.quando");
        }
    }

    private void Item(ItemPortavel item, string caminho)
    {
        if (Presente(item.Regras, $"{caminho}.regras", "Informe as regras do item."))
        {
            RegrasDoCampo(item.Regras, $"{caminho}.regras");
        }

        Lista(item.Oferta, $"{caminho}.oferta", static (_, _) => { });
    }

    private void ExibicaoEObrigatoriedade(ExibicaoEObrigatoriedadeInput? regras, string caminho)
    {
        Predicado(regras?.Exibicao, $"{caminho}.exibicao");
        Predicado(regras?.Obrigatoriedade?.Predicado, $"{caminho}.obrigatoriedade.predicado");
    }

    private void RegrasDoCampo(RegrasDoCampoInput? regras, string caminho)
    {
        Predicado(regras?.Exibicao, $"{caminho}.exibicao");
        Predicado(regras?.Obrigatoriedade?.Predicado, $"{caminho}.obrigatoriedade.predicado");
        Lista(regras?.Restricoes, $"{caminho}.restricoes", Restricao);
        if (regras?.Impedimento is { } impedimento)
        {
            Predicado(impedimento.Quando, $"{caminho}.impedimento.quando");
        }
    }

    private void Restricao(RestricaoValorInput restricao, string caminho)
    {
        Lista(restricao.Entradas, $"{caminho}.entradas", Entrada);
        Lista(restricao.Fatos, $"{caminho}.fatos", static (_, _) => { });
    }

    private void Entrada(OpcoesCondicionadasInput entrada, string caminho)
    {
        Predicado(entrada.Quando, $"{caminho}.quando");
        ListaObrigatoria(entrada.Valores, $"{caminho}.valores", "Informe os valores do grupo de opções.", static (_, _) => { });
    }

    private void Predicado(IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? predicado, string caminho) =>
        Lista(predicado, caminho, (clausula, daClausula) => Lista(clausula, daClausula, static (_, _) => { }));

    private void Lista<T>(IReadOnlyList<T>? lista, string caminho, Action<T, string> dentro)
        where T : class
    {
        for (int posicao = 0; posicao < (lista?.Count ?? 0); posicao++)
        {
            string doElemento = $"{caminho}[{posicao}]";
            if (lista![posicao] is { } elemento)
            {
                dentro(elemento, doElemento);
            }
            else
            {
                _recusas.Add(new FieldError(doElemento, new DomainError(
                    FormularioPortavelErrorCodes.EstruturaInvalida, "O elemento das regras é nulo.")));
            }
        }
    }
}
