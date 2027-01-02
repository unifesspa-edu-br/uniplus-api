namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using Unifesspa.UniPlus.Verificador.Pdf;

using static Unifesspa.UniPlus.Verificador.Pdf.LeitorDeValoresDoPdf;

/// <summary>
/// O que as revisões mudam no PDF gerado. Cada uma precisa acrescentar exatamente uma assinatura e nada mais, em comparação
/// com o PDF gerado e com as revisões anteriores a ela.
/// </summary>
public sealed class MudancasDaAssinatura
{
    private readonly DocumentoGerado _gerado;
    private readonly List<AssinaturaNoPdf> _assinaturas = [];

    // Os objetos do PDF gerado, com o que as revisões já aceitas gravaram.
    private readonly Dictionary<int, ValorDoPdf> _objetos;

    // Os objetos da revisão em conferência que ainda não cumpriram um papel nela. No fim, não pode sobrar nenhum.
    private Dictionary<int, ValorDoPdf> _semPapel = [];

    private FormularioDasAssinaturas _formulario = FormularioDasAssinaturas.SemAssinaturas;
    private int _primeiroNumeroNovo;

    private MudancasDaAssinatura(DocumentoGerado gerado)
    {
        _gerado = gerado;
        _objetos = new Dictionary<int, ValorDoPdf>(gerado.Objetos);
        _primeiroNumeroNovo = gerado.Estado.Trailer.Size;
    }

    /// <summary>
    /// As assinaturas aceitas, na ordem. Quem chama precisa comparar a quantidade com a esperada. A menos, falta assinatura. A
    /// mais, a leitura parou na primeira excedente e o resto do arquivo não foi lido: ele nunca pode ser aceito.
    /// </summary>
    public IReadOnlyList<AssinaturaNoPdf> Assinaturas => _assinaturas.AsReadOnly();

    /// <summary>O motivo da primeira revisão com problema. Nulo quando não há recusa.</summary>
    public RecusaDaRevisao? Recusa { get; private set; }

    /// <summary>A posição da revisão recusada, a partir de 1. Nula quando não há recusa.</summary>
    public int? PosicaoDaRecusada => Recusa is null ? null : _assinaturas.Count + 1;

    /// <summary>Só o nome do tipo da exceção que interrompeu a leitura ou a conferência. Nulo quando não houve exceção.</summary>
    public string? TipoDaExcecao { get; private set; }

    /// <param name="gerado">O PDF de que a primeira revisão partiu.</param>
    /// <param name="leitura">As revisões lidas. As anteriores a uma recusa da leitura são conferidas antes de ela valer.</param>
    /// <param name="tamanhoDoArquivo">Quantos bytes tem o arquivo assinado inteiro.</param>
    public static MudancasDaAssinatura Conferir(DocumentoGerado gerado, ResultadoDaLeituraDasRevisoes leitura, int tamanhoDoArquivo)
    {
        ArgumentNullException.ThrowIfNull(gerado);
        ArgumentNullException.ThrowIfNull(leitura);
        MudancasDaAssinatura mudancas = new(gerado);
        try
        {
            mudancas.AcrescentarTodas(leitura, tamanhoDoArquivo);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            (mudancas.Recusa, mudancas.TipoDaExcecao) = (RecusaDaRevisao.FormatoNaoReconhecido, ex.GetType().Name);
        }

        return mudancas;
    }

    private void AcrescentarTodas(ResultadoDaLeituraDasRevisoes leitura, int tamanhoDoArquivo) =>
        (Recusa, TipoDaExcecao) = leitura.Revisoes.All(revisao => AcrescentaUmaAssinatura(revisao, tamanhoDoArquivo))
            ? (leitura.Recusa, leitura.TipoDaExcecao)
            : (RecusaDaRevisao.AlteracaoAlemDaAssinatura, null);

    /// <summary>Confere a revisão e, quando ela só acrescenta uma assinatura, passa a comparar as seguintes também com ela.</summary>
    private bool AcrescentaUmaAssinatura(RevisaoDoPdf revisao, int tamanhoDoArquivo)
    {
        _semPapel = revisao.Objetos.Where(objeto => !EReferenciasDaRevisao(objeto))
            .ToDictionary(static objeto => objeto.Numero, static objeto => objeto.Valor);
        if (FormularioComMaisUmCampo() is not { } formulario
            || AssinaturaDoUltimoCampo(formulario) is not { } assinatura
            || _semPapel.Count > 0
            || !assinatura.Trecho.CobreTudoMenos(assinatura.Bloco, revisao, tamanhoDoArquivo))
        {
            return false;
        }

        Guardar(revisao, formulario, assinatura);
        return true;
    }

    private void Guardar(RevisaoDoPdf revisao, FormularioDasAssinaturas formulario, AssinaturaNoPdf assinatura)
    {
        foreach (ObjetoDoPdf objeto in revisao.Objetos)
        {
            _objetos[objeto.Numero] = objeto.Valor;
        }

        _assinaturas.Add(assinatura);
        _formulario = formulario;
        _primeiroNumeroNovo = revisao.EstadoFinal.Trailer.Size;
    }

    private bool EReferenciasDaRevisao(ObjetoDoPdf objeto) =>
        objeto.Numero >= _primeiroNumeroNovo && objeto.Valor is ValorDoPdf.StreamDoPdf stream && stream.EDoTipo("XRef");

    /// <summary>O formulário depois da revisão. Nulo quando ele ou o catálogo mudou além do campo novo.</summary>
    private FormularioDasAssinaturas? FormularioComMaisUmCampo()
    {
        int numeroDoCatalogo = _gerado.Estado.Trailer.Root.NumeroDoObjeto;
        ValorDoPdf.Dicionario anterior = (ValorDoPdf.Dicionario)_objetos[numeroDoCatalogo];
        if (Atual(numeroDoCatalogo) is not ValorDoPdf.Dicionario catalogo)
        {
            return null;
        }

        Exigir(!catalogo.Valores.ContainsKey("Perms"));
        return catalogo.Sem("AcroForm") == anterior.Sem("AcroForm")
            && Seguir("AcroForm", anterior, catalogo) is ValorDoPdf.Dicionario dados
            && Seguir("Fields", _formulario.Dados, dados) is ValorDoPdf.Lista campos
            && new FormularioDasAssinaturas(dados, campos) is var formulario
            && formulario.SoAcrescentaUmCampo(_formulario, Montar(dados.Sem("Fields"), nivel: 1)) ? formulario : null;
    }

    /// <summary>A assinatura acrescentada. Nula quando o campo não é um objeto novo ou quando a página mudou além dele.</summary>
    private AssinaturaNoPdf? AssinaturaDoUltimoCampo(FormularioDasAssinaturas formulario)
    {
        if (Montar(formulario.UltimoCampo, nivel: 1) is not ValorDoPdf.Dicionario campo)
        {
            return null;
        }

        AssinaturaNoPdf assinatura = AssinaturaNoPdf.De(campo, _gerado.Paginas, _assinaturas);
        return PaginaSoGanhaOCampo(_gerado.Paginas[assinatura.Pagina - 1], formulario.UltimoCampo) ? assinatura : null;
    }

    private bool PaginaSoGanhaOCampo(int numeroDaPagina, ValorDoPdf campo)
    {
        ValorDoPdf.Dicionario anterior = (ValorDoPdf.Dicionario)_objetos[numeroDaPagina];
        ValorDoPdf? anotacoes = anterior["Annots"] is ValorDoPdf.Referencia separadas
            ? _objetos[separadas.NumeroDoObjeto]
            : anterior["Annots"];

        return Atual(numeroDaPagina) is ValorDoPdf.Dicionario pagina
            && pagina.Sem("Annots") == anterior.Sem("Annots")
            && Seguir("Annots", anterior, pagina) == (anotacoes as ValorDoPdf.Lista ?? new ValorDoPdf.Lista([])).Com(campo);
    }

    /// <summary>
    /// O valor da chave, buscado no objeto separado quando a chave é uma referência. Esse objeto só pode ser novo ou o mesmo que
    /// a chave já indicava; outro qualquer não é seguido.
    /// </summary>
    private ValorDoPdf? Seguir(string chave, ValorDoPdf.Dicionario anterior, ValorDoPdf.Dicionario atual) =>
        atual[chave] is ValorDoPdf.Referencia referencia && referencia == anterior[chave]
            ? Atual(referencia.NumeroDoObjeto)
            : RetirarNovo(atual[chave]) ?? atual[chave];

    /// <summary>O objeto como fica depois da revisão, tenha ela o gravado de novo ou não.</summary>
    private ValorDoPdf? Atual(int numero) =>
        _semPapel.Remove(numero, out ValorDoPdf? gravado) ? gravado : _objetos.GetValueOrDefault(numero);

    /// <summary>O objeto novo da revisão que a referência indica. Cada um só é entregue uma vez, porque só tem um papel.</summary>
    private ValorDoPdf? RetirarNovo(ValorDoPdf? referencia) =>
        referencia is ValorDoPdf.Referencia { Geracao: 0 } nova
        && nova.NumeroDoObjeto >= _primeiroNumeroNovo
        && _semPapel.Remove(nova.NumeroDoObjeto, out ValorDoPdf? gravado) ? gravado : null;

    /// <summary>
    /// Põe os objetos novos no lugar das referências a eles, uma vez só em cada. As que não são de objeto novo, ou que levam a
    /// outra referência, ficam como estão.
    /// </summary>
    private ValorDoPdf Montar(ValorDoPdf valor, int nivel)
    {
        Exigir(nivel <= MaiorQuantidadeDeNiveis);

        return valor switch
        {
            ValorDoPdf.Referencia => RetirarNovo(valor) is { } gravado and not ValorDoPdf.Referencia ? Montar(gravado, nivel + 1) : valor,
            ValorDoPdf.Lista lista => new ValorDoPdf.Lista([.. lista.Itens.Select(item => Montar(item, nivel + 1))]),
            ValorDoPdf.StreamDoPdf stream => stream with { Dados = Montar(stream.Dados, nivel) },
            ValorDoPdf.Dicionario dados => Montar(dados, nivel),
            _ => valor,
        };
    }

    private ValorDoPdf.Dicionario Montar(ValorDoPdf.Dicionario dados, int nivel) =>
        new(dados.Valores.ToDictionary(static par => par.Key, par => Montar(par.Value, nivel + 1), StringComparer.Ordinal));
}
