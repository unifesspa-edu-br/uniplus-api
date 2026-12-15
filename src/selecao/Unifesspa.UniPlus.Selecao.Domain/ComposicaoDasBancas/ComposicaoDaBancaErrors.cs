namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;

public static class ComposicaoDaBancaErrors
{
    public static DomainError MotivoInvalido() => new(ComposicaoDaBancaErrorCodes.MotivoInvalido, "Informe um motivo com até 500 caracteres.");
    public static DomainError FuncaoIncompativel() => new(ComposicaoDaBancaErrorCodes.FuncaoIncompativel, "A função exige titularidade válida.");
    public static DomainError IdentificacaoDaPessoaInvalida() => new(ComposicaoDaBancaErrorCodes.IdentificacaoDaPessoaInvalida, "A identificação da pessoa é obrigatória, com até 255 caracteres válidos.");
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
    public static DomainError SubstituidaNaoETitular(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular, $"A designação {id} não é de titular registrada da banca.");
    public static DomainError SubstitutaNaoEVice(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice, $"A designação {id} não é a vice-presidência vigente.");
    public static DomainError SubstitutaNaoESuplente(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente, $"A designação {id} não é de suplente registrada da banca.");
    public static DomainError AtuaEmBancaParalelaNoPeriodo() => new(ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo, "A pessoa substituta atua em outra banca paralela no período da substituição.");
    public static DomainError DesignacaoEmMontagem(Guid id) => new(ComposicaoDaBancaErrorCodes.DesignacaoEmMontagem, $"A designação {id} está em montagem. Para removê-la, faça a retirada.");
    public static DomainError DesignacaoJaRevogada(Guid id) => new(ComposicaoDaBancaErrorCodes.DesignacaoJaRevogada, $"A designação {id} já foi revogada.");
    public static DomainError SubstituicaoSemEfeito(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstituicaoSemEfeito, $"A substituição {id} não tem efeito a encurtar.");
    public static DomainError DesignacaoNaoEncontrada(Guid id) => new(ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada, $"A designação {id} não foi encontrada.");
    public static DomainError ConflitoDeConcorrencia() => new(ComposicaoDaBancaErrorCodes.ConflitoDeConcorrencia, "A banca foi alterada por outra pessoa. Tente novamente.");
    public static DomainError SubstituicaoNaoEncontrada(Guid id) => new(ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada, $"A substituição {id} não foi encontrada.");
}
