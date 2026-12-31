namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Contatos das pessoas das portarias de um processo. Telefone e e-mail são gravados cifrados.</summary>
public interface IContatoDaPessoaNoProcessoRepository
{
    /// <summary>Devolve os e-mails institucionais das pessoas pedidas no processo; exclui quem não tem endereço ou não coincide em emissor e conta.</summary>
    Task<IReadOnlyList<Email>> ListarEmailsInstitucionaisAsync(
        Guid processoSeletivoId, IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken);

    /// <summary>Os contatos gravados das pessoas pedidas; quem não tem contato não volta.</summary>
    Task<IReadOnlyList<ContatoDaPessoaNoProcesso>> ListarAsync(
        Guid processoSeletivoId, IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken);

    /// <summary>Faz quem inclui ou retira a pessoa de portarias do processo esperar a vez, até o fim da transação.</summary>
    Task TravarAsync(Guid processoSeletivoId, PessoaDaBanca pessoa, CancellationToken cancellationToken);

    /// <summary>Confere se existe contato sem ler seus dados.</summary>
    Task<bool> ExisteAsync(Guid processoSeletivoId, PessoaDaBanca pessoa, CancellationToken cancellationToken);

    /// <summary>Inclui o contato ou troca o que a pessoa já tem no processo.</summary>
    Task GravarAsync(ContatoDaPessoaNoProcesso contato, CancellationToken cancellationToken);

    /// <summary>Grava o e-mail institucional quando a pessoa já tem contato no processo.</summary>
    Task<bool> GravarEmailInstitucionalAsync(Guid processoSeletivoId, PessoaDaBanca pessoa, Email email, CancellationToken cancellationToken);

    Task RemoverAsync(Guid processoSeletivoId, PessoaDaBanca pessoa, CancellationToken cancellationToken);
}
