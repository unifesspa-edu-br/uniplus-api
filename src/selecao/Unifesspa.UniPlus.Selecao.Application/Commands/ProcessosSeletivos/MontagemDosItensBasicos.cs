namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os itens básicos montados, na ordem do código, e as recusas em dois grupos: as que impedem montar o conjunto (forma,
/// cadastro e coletabilidade do item que entra no formulário) e as da conferência de cada item montado, que não impedem
/// a conferência da estrutura. <see cref="ContinuaNaoColetavel"/> marca o item que já está no formulário e deixou de ser
/// coletável: o conjunto não é reconferido, e a verificação de coletabilidade adiante dá a causa.
/// </summary>
internal sealed class ItensBasicosMontados
{
    public List<DadoColetado> Itens { get; } = [];

    public List<FieldError> RecusasDoCadastro { get; } = [];

    public List<FieldError> RecusasDosItens { get; } = [];

    public bool ContinuaNaoColetavel { get; set; }
}

/// <summary>
/// Monta cada item básico do conjunto do código contra o catálogo de hoje, sem conferir as regras na criação, como a gravação
/// do item faz: o item do código entra ou continua no formulário, e o que se confere é o item gravado, com a regra do dado já
/// coletado (só o campo é conferido).
/// </summary>
internal sealed class MontagemDosItensBasicos(
    ProcessoSeletivo processo, ContextoDoCatalogo contexto, IReadOnlySet<string> dadosJaColetados, IReadOnlySet<string> dadosNoFormulario,
    int posicaoDoFormulario)
{
    // O item é lido sozinho, na posição zero do pedido de leitura.
    private const string PrefixoDoItemLido = "itens[0]";

    private readonly IReadOnlyDictionary<string, string> _caminhos = ItensDoFormularioNoDocumento.CaminhosDoFormulario(processo, posicaoDoFormulario);
    private readonly IReadOnlyDictionary<string, CopiaDoItemNoCatalogo> _copias = ReconferenciaDasCopiasDoItem.CopiasDoCatalogo(contexto.Dados.Values);
    private readonly GruposLidos _semGrupos = LeituraDosItensDoFormulario.LerGrupos([], contexto);

    public ItensBasicosMontados Montar(IEnumerable<DadoColetadoInput> basicos)
    {
        ItensBasicosMontados montados = new();
        foreach (DadoColetadoInput basico in basicos)
        {
            Acrescentar(montados, basico);
        }

        return montados;
    }

    private void Acrescentar(ItensBasicosMontados montados, DadoColetadoInput basico)
    {
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([basico], contexto);
        if (lidos.Erros.Count > 0 || lidos.Itens[0].Configuracao is not { } configuracao)
        {
            montados.RecusasDoCadastro.AddRange(lidos.Erros.Select(e => NoItem(e, basico)));
        }
        else if (ConferenciaNoCatalogo.DadoDoItem(basico.DadoCodigo, contexto.DadosDasRegras) is { } naoColetavel)
        {
            RecusarDadoSemCadastro(montados, basico, new FieldError("dadoCodigo", naoColetavel));
        }
        else
        {
            AcrescentarOItem(montados, basico, lidos, configuracao);
        }
    }

    private void RecusarDadoSemCadastro(ItensBasicosMontados montados, DadoColetadoInput basico, FieldError recusa)
    {
        if (dadosNoFormulario.Contains(basico.DadoCodigo))
        {
            montados.ContinuaNaoColetavel = true;
        }
        else
        {
            montados.RecusasDoCadastro.Add(NoItem(recusa, basico));
        }
    }

    private void AcrescentarOItem(ItensBasicosMontados montados, DadoColetadoInput basico, ItensLidos lidos, ConfiguracaoDoItem configuracao)
    {
        DadoCandidatoView dado = contexto.Dados[basico.DadoCodigo];
        RegrasDoCampo regras = configuracao.RegrasComExibicao(EntradaDeRegras.Predicado(basico.Regras?.Exibicao).Value);
        Result<DadoColetado> criado = EscritaDosItens.CriarComAsCopiasDoCatalogo(basico, configuracao.TipoDeCampo, regras, dado);
        if (criado.IsFailure)
        {
            montados.RecusasDoCadastro.AddRange(criado.Errors.Select(e => NoItem(e, basico)));
            return;
        }

        montados.Itens.Add(criado.Value!);
        montados.RecusasDosItens.AddRange(Conferir(criado.Value!, dado, lidos).Select(e => NoItem(e, basico)));
    }

    private IEnumerable<FieldError> Conferir(DadoColetado item, DadoCandidatoView dado, ItensLidos lidos) =>
    [
        .. ConferenciaDoItemNoCatalogo.DoItemGravado(item, dado, dadosJaColetados.Contains(item.DadoCodigo), contexto),
        .. RegrasDaColeta.RecusasDasCopias([item], _copias, dadosJaColetados).Select(static r => r.Erro),
        .. ResolucaoDosItensNoCatalogo.RecusasDoVinculoNovo(processo, contexto, lidos, _semGrupos),
    ];

    // O item que o documento não traz não tem caminho próprio: a recusa aponta a lista de itens do formulário que guarda o conjunto.
    private FieldError NoItem(FieldError erro, DadoColetadoInput basico)
    {
        bool noDocumento = _caminhos.TryGetValue(basico.DadoCodigo, out string? caminho);
        string? campo = erro.Field?.Replace(PrefixoDoItemLido, string.Empty, StringComparison.Ordinal).TrimStart('.');
        FieldError recusa = noDocumento ? erro with { Field = campo } : erro with { Field = string.Empty, Origem = erro.Origem ?? basico.DadoCodigo };
        return ReconferenciaDasCopiasDoItem.DoItem(
            recusa, caminho ?? $"formularios[{posicaoDoFormulario}].itens", basico.Apresentacao?.Rotulo, basico.DadoCodigo,
            dadosJaColetados.Contains(basico.DadoCodigo));
    }
}
