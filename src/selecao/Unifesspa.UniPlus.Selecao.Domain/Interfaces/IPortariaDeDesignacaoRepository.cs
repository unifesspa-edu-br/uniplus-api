namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Portarias de um processo, com as análises a que se aplicam e as pessoas que constam nelas.</summary>
public interface IPortariaDeDesignacaoRepository
{
    Task<IReadOnlyList<PortariaDeDesignacao>> ListarAsync(Guid processoSeletivoId, CancellationToken cancellationToken);

    /// <summary>As análises a que a portaria se aplica, sem as pessoas; vazia quando a portaria não é do processo.</summary>
    Task<IReadOnlyList<Guid>> ListarAnalisesAsync(Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken);

    /// <summary>O número de cada portaria citada e o identificador, nelas, das contas citadas; das pessoas nada mais é lido.</summary>
    Task<IReadOnlyList<PortariaCitada>> ListarCitadasAsync(
        Guid processoSeletivoId, IReadOnlyCollection<(Guid PortariaId, PessoaDaBanca Pessoa)> citacoes,
        CancellationToken cancellationToken);

    /// <summary>As portarias do processo com as análises, sem as pessoas.</summary>
    Task<IReadOnlyList<PortariaDeDesignacao>> ListarSemPessoasAsync(Guid processoSeletivoId, CancellationToken cancellationToken);

    /// <summary>Por portaria, quantas pessoas não retiradas constam pelas análises pedidas.</summary>
    Task<IReadOnlyDictionary<Guid, int>> ContarPessoasAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> analiseIds, CancellationToken cancellationToken);

    Task<PortariaDeDesignacao?> ObterAsync(Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken);

    /// <summary>A portaria com as análises e só as pessoas das análises pedidas, sem rastreamento: não serve para gravar.</summary>
    Task<PortariaDeDesignacao?> ObterComPessoasDasAnalisesAsync(
        Guid processoSeletivoId, Guid portariaId, IReadOnlyCollection<Guid> analiseIds, CancellationToken cancellationToken);

    /// <summary>
    /// As portarias do processo em que a conta consta, com as análises e só os registros dela, inclusive o retirado, sem
    /// rastreamento.
    /// </summary>
    Task<IReadOnlyList<PortariaDeDesignacao>> ListarDaPessoaAsync(
        Guid processoSeletivoId, PessoaDaBanca pessoa, CancellationToken cancellationToken);

    /// <summary>Trava a portaria até o fim da transação e devolve-a rastreada.</summary>
    Task<PortariaDeDesignacao?> ObterParaAlteracaoAsync(Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken);

    /// <summary>Faz quem grava número de portaria no processo esperar a vez, até o fim da transação.</summary>
    Task TravarNumeracaoAsync(Guid processoSeletivoId, CancellationToken cancellationToken);

    /// <summary>Se outra portaria do processo já usa o número, na forma em que ele é gravado.</summary>
    Task<bool> ExisteNumeroAsync(Guid processoSeletivoId, string numero, Guid? excetoPortariaId, CancellationToken cancellationToken);

    /// <summary>As designações que citam cada portaria, inclusive as em montagem e as revogadas.</summary>
    Task<ILookup<Guid, UsoDaPortaria>> ListarUsosAsync(IReadOnlyCollection<Guid> portariaIds, CancellationToken cancellationToken);

    Task AdicionarAsync(PortariaDeDesignacao portaria, CancellationToken cancellationToken);

    /// <summary>A versão gravada da portaria, sem carregá-la; nula quando ela não existe.</summary>
    Task<uint?> ObterVersaoAsync(Guid processoSeletivoId, Guid portariaId, CancellationToken cancellationToken);

    /// <summary>A portaria em que a pessoa consta, travada em leitura até o fim da transação.</summary>
    Task<PortariaDeDesignacao?> ObterParaEscolhaAsync(Guid processoSeletivoId, Guid pessoaDaPortariaId, CancellationToken cancellationToken);

    /// <summary>Segura as portarias até o fim da transação, na ordem do identificador, sem impedir quem só as lê.</summary>
    Task TravarParaConfirmarAsync(Guid processoSeletivoId, IReadOnlyCollection<Guid> portarias, CancellationToken cancellationToken);

    /// <summary>Apaga a linha de quem nunca foi designado. A de quem já foi designado fica, só com a marca de retirada.</summary>
    void Excluir(PessoaDaPortaria pessoa);

    /// <summary>Faz a linha da portaria mudar de versão mesmo quando só as análises mudam.</summary>
    void MarcarAlterada(PortariaDeDesignacao portaria);

    /// <summary>A versão da linha de uma portaria obtida por este repositório, para o <c>ETag</c>.</summary>
    uint ObterVersaoDaLinha(PortariaDeDesignacao portaria);
}
