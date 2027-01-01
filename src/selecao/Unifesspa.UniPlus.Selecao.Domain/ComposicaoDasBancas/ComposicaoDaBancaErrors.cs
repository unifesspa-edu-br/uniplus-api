namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;

public static class ComposicaoDaBancaErrors
{
    private const string CondicaoParaAtuarNasDuas = "Ela só pode atuar nas duas se os períodos de trabalho cadastrados das duas não coincidirem.";
    private const string CondicaoParaAtuarEmTodas = "Ela só pode atuar em todas se os períodos de trabalho cadastrados não coincidirem.";

    public static DomainError MotivoInvalido() => new(ComposicaoDaBancaErrorCodes.MotivoInvalido, "Informe um motivo com até 500 caracteres.");
    public static DomainError FuncaoIncompativel() => new(ComposicaoDaBancaErrorCodes.FuncaoIncompativel, "A função exige titularidade válida.");
    public static DomainError InicioDaVigenciaObrigatorio() => new(ComposicaoDaBancaErrorCodes.InicioDaVigenciaObrigatorio, "Informe o início da vigência.");
    public static DomainError ComposicaoNaoEncontrada(Guid bancaId) => new(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada, $"A banca {bancaId} não foi encontrada.");
    public static DomainError TitularidadeDesconhecida() => new(ComposicaoDaBancaErrorCodes.TitularidadeDesconhecida, "A titularidade informada não existe.");
    public static DomainError FuncaoDesconhecida() => new(ComposicaoDaBancaErrorCodes.FuncaoDesconhecida, "A função informada não existe.");
    public static DomainError VigenciaInvalida() => new(ComposicaoDaBancaErrorCodes.VigenciaInvalida, "O fim da vigência deve ser posterior ao início.");
    public static DomainError PessoaRepetidaNaComposicao(Guid id) => new(ComposicaoDaBancaErrorCodes.PessoaRepetidaNaComposicao, $"A pessoa já consta na designação {id} em período sobreposto.");
    public static DomainError ImpedidaPorInscricaoNoProcesso() => new(ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso, "A pessoa tem inscrição enviada no processo.");
    public static DomainError DesignacaoJaRegistrada(Guid id) => new(ComposicaoDaBancaErrorCodes.DesignacaoJaRegistrada, $"A designação {id} já foi registrada. Para encerrá-la, faça a revogação.");
    public static DomainError PeriodoSobreposto(Guid id) => new(ComposicaoDaBancaErrorCodes.PeriodoSobreposto, $"O período se sobrepõe ao de outra substituição da designação {id}.");
    public static DomainError PeriodoForaDaVigencia(Guid id) => new(ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia, $"O período está fora da vigência da designação {id}.");
    public static DomainError PeriodoDaSubstituicaoInvalido() => new(ComposicaoDaBancaErrorCodes.PeriodoDaSubstituicaoInvalido, "O período da substituição deve ter fim posterior ao início.");
    public static DomainError SubstituicaoNaoPermitida() => new(ComposicaoDaBancaErrorCodes.SubstituicaoNaoPermitida, "Esta pessoa não pode ser substituta nesta banca. Indique outra pessoa.");
    public static DomainError SubstituidaNaoETitular(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular, $"A designação {id} não é de titular registrada da banca.");
    public static DomainError FormaDaSubstitutaInvalida() => new(ComposicaoDaBancaErrorCodes.FormaDaSubstitutaInvalida, "Informe exatamente uma forma de substituta: designação existente ou suplente da portaria.");
    public static DomainError SubstitutaNaoEVice() => new(ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice, "A substituta indicada não é a vice-presidência vigente.");
    public static DomainError SubstitutaNaoEVice(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice, $"A designação {id} não é a vice-presidência vigente.");
    public static DomainError SubstitutaNaoESuplente(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente, $"A designação {id} não é de suplente registrada da banca.");
    public static DomainError AtuaEmBancaParalelaNoPeriodo() => new(ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo,
        "A pessoa substituta já atua, no período da substituição, em outra banca que faz a mesma análise. " + CondicaoParaAtuarNasDuas);
    public static DomainError DesignacaoEmMontagem(Guid id) => new(ComposicaoDaBancaErrorCodes.DesignacaoEmMontagem, $"A designação {id} está em montagem. Para removê-la, faça a retirada.");
    public static DomainError DesignacaoJaRevogada(Guid id) => new(ComposicaoDaBancaErrorCodes.DesignacaoJaRevogada, $"A designação {id} já foi revogada.");
    public static DomainError SubstituicaoSemEfeito(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstituicaoSemEfeito, $"A substituição {id} não tem efeito a encurtar.");
    public static DomainError DesignacaoNaoEncontrada(Guid id) => new(ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada, $"A designação {id} não foi encontrada.");
    public static DomainError ConflitoDeConcorrencia() => new(ComposicaoDaBancaErrorCodes.ConflitoDeConcorrencia, "A banca foi alterada por outra pessoa. Tente novamente.");
    public static DomainError SubstituicaoNaoEncontrada(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada, $"A substituição {id} não foi encontrada.");
    public static DomainError PessoaRepetidaNaComposicao() => new(ComposicaoDaBancaErrorCodes.PessoaRepetidaNaComposicao, "A pessoa já consta na composição em período sobreposto.");
    public static DomainError ConfiguracaoNaoPublicada() => new(ComposicaoDaBancaErrorCodes.ConfiguracaoNaoPublicada, "A banca não consta na configuração publicada do processo.");
    public static DomainError SemDesignacaoEmMontagem() => new(ComposicaoDaBancaErrorCodes.SemDesignacaoEmMontagem, "A banca não tem designação em montagem para confirmar.");
    public static DomainError TitularesForaDoDeclarado(int titulares, int minimo, int maximo) => new(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado,
        $"O maior número de titulares ao mesmo tempo na composição é {titulares}, e a banca declara {Declarado(minimo, maximo)}.");
    public static DomainError SuplentesAcimaDoDeclarado(int suplentes, int maximo) => new(ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado,
        $"O maior número de suplentes ao mesmo tempo na composição é {suplentes}, e a banca declara no máximo {maximo}.");
    public static DomainError PresidenciaForaDoDeclarado() => new(ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado,
        "Quando a banca exige presidência, ela precisa estar na banca ao mesmo tempo que o mínimo de titulares, e há no máximo uma presidência por vez.");
    public static DomainError ViceForaDoDeclarado() => new(ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado,
        "A composição só pode ter vice-presidência titular quando a banca a declara, e no máximo uma ao mesmo tempo.");
    public static DomainError PessoaEmBancaParalela(IReadOnlyList<string> bancas) => new(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela,
        $"A pessoa já atua {TrechoDasBancas(bancas ?? throw new ArgumentNullException(nameof(bancas)))} {Condicao(bancas)}");
    public static DomainError TitularEmBancaParalela(IReadOnlyList<string> bancas) => new(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela,
        $"{(bancas?.Count == 1 ? "Uma das pessoas titulares" : "Há pessoa titular que")} já atua {TrechoDasBancas(bancas ?? throw new ArgumentNullException(nameof(bancas)))} {Condicao(bancas)}");

    private static string Condicao(IReadOnlyList<string> bancas) => bancas.Count == 1 ? CondicaoParaAtuarNasDuas : CondicaoParaAtuarEmTodas;

    private static string TrechoDasBancas(IReadOnlyList<string> bancas) => bancas.Count == 1
        ? $"na banca «{bancas[0]}», que faz a mesma análise."
        : $"nas bancas {string.Join(", ", bancas.Take(bancas.Count - 1).Select(nome => $"«{nome}»"))} e «{bancas[^1]}», que fazem a mesma análise.";

    public static DomainError TitularForaDaBancaCompleta(Guid id) => new(ComposicaoDaBancaErrorCodes.TitularForaDaBancaCompleta,
        $"A designação {id} é de titular que, a partir de agora, não participa da banca em nenhum momento em que ela está completa.");

    private static string Declarado(int minimo, int maximo) => minimo == maximo ? $"{minimo}" : $"de {minimo} a {maximo}";
}
